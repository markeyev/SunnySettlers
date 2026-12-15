using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;

namespace SunnySettlers.World
{
    /// <summary>
    /// Centralized per-frame driver for tree wind sway/regrowth, fertile wheat sway, and river fish swimming.
    /// Replaces hundreds of individual MonoBehaviour Update() calls and skips fogged or off-screen visuals.
    /// </summary>
    public class AmbientAnimationSystem : MonoBehaviour
    {
        private DioramaWorldBuilder _world;
        private FogOfWarSystem _fog;
        private SettlementDirector _director;

        private ResourceNode[] _trees = Array.Empty<ResourceNode>();
        private Vector2Int[] _treeZones = Array.Empty<Vector2Int>();
        private FertileFieldNode[] _fields = Array.Empty<FertileFieldNode>();
        private FishShoalNode[] _shoals = Array.Empty<FishShoalNode>();
        private int _syncedSeed = int.MinValue;
        private int _syncedBuildGeneration = -1;

        public void Initialize(DioramaWorldBuilder world, FogOfWarSystem fog, SettlementDirector director)
        {
            _world = world;
            _fog = fog;
            _director = director;
            RebuildCache();
        }

        public void RebuildCache()
        {
            if (_world == null) return;
            _syncedSeed = _world.CurrentSeed;
            _syncedBuildGeneration = _world.BuildGeneration;

            List<ResourceNode> nodes = _world.ResourceNodes;
            int treeCount = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].IsTree) treeCount++;
            }

            _trees = new ResourceNode[treeCount];
            _treeZones = new Vector2Int[treeCount];
            TerritorySystem territory = _director != null ? _director.Territory : null;

            int idx = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode rn = nodes[i];
                if (rn == null || !rn.IsTree) continue;
                _trees[idx] = rn;
                _treeZones[idx] = territory != null ? territory.WorldToZone(rn.transform.position) : Vector2Int.zero;
                idx++;
            }

            List<FertileFieldNode> fields = _world.FertileFields;
            _fields = new FertileFieldNode[fields.Count];
            for (int i = 0; i < fields.Count; i++) _fields[i] = fields[i];

            List<FishShoalNode> shoals = _world.FishShoals;
            _shoals = new FishShoalNode[shoals.Count];
            for (int i = 0; i < shoals.Count; i++) _shoals[i] = shoals[i];
        }

        private void Update()
        {
            if (_world == null) return;
            if (_syncedBuildGeneration != _world.BuildGeneration || _syncedSeed != _world.CurrentSeed)
            {
                RebuildCache();
            }

            float t = Time.time;
            float dt = Time.deltaTime;
            Faction localFaction = _director != null ? _director.LocalFaction : Faction.Blue;
            FogOfWarSystem fog = _fog;

            for (int i = 0; i < _trees.Length; i++)
            {
                ResourceNode tree = _trees[i];
                if (tree == null) continue;

                if (tree.NeedsRegrowTick)
                {
                    tree.TickRegrow(dt);
                }

                if (fog == null || fog.IsZoneExplored(localFaction, _treeZones[i]))
                {
                    tree.TickAmbientSway(t);
                }
            }

            for (int i = 0; i < _fields.Length; i++)
            {
                FertileFieldNode field = _fields[i];
                if (field == null) continue;
                if (fog == null || fog.IsZoneExplored(localFaction, field.ZoneCoord))
                {
                    field.TickAmbientSway(t);
                }
            }

            for (int i = 0; i < _shoals.Length; i++)
            {
                FishShoalNode shoal = _shoals[i];
                if (shoal == null) continue;
                if (fog == null || fog.IsZoneExplored(localFaction, shoal.ZoneCoord))
                {
                    shoal.TickAmbientSwim(dt);
                }
            }
        }
    }
}
