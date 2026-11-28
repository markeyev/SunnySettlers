using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Builds the sunlit wooden-toy diorama island, sparkling sea, dirt trails, wildflowers, forests, stone outcrops, and roaming deer.
    /// </summary>
    public class DioramaWorldBuilder : MonoBehaviour
    {
        public GameObject GroundObject { get; private set; }
        public readonly List<ResourceNode> ResourceNodes = new List<ResourceNode>();
        public readonly List<WildlifeAgent> Wildlife = new List<WildlifeAgent>();

        private Transform _seaPlane;
        private float _seaPhase;

        public void BuildWorld()
        {
            Random.InitState(20261128);

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);

            // Playable meadow plateau (with BoxCollider for mouse raycasting)
            Material grassMat = Palette.GetLit("MeadowGrass", Palette.MeadowGrass, 0.12f, 0f, "grass");
            GroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GroundObject.name = "IslandMeadowGround";
            GroundObject.transform.SetParent(worldRoot, false);
            GroundObject.transform.position = new Vector3(0f, -0.50f, 0f);
            GroundObject.transform.localScale = new Vector3(GameConfig.IslandHalfExtent * 2f, 1.0f, GameConfig.IslandHalfExtent * 2f);
            GroundObject.GetComponent<Renderer>().sharedMaterial = grassMat;

            // Warm sandy beach shelf around the island
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "stone");
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "SandShelf", new Vector3(0f, -0.88f, 0f), new Vector3(91f, 0.65f, 91f), Vector3.zero, sandMat);

            // Deep wooden tabletop diorama rim underneath sand
            Material rimWood = Palette.GetLit("DioramaBoxWood", Palette.TimberDark, 0.28f, 0f, "wood");
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "DioramaPlinth", new Vector3(0f, -3.4f, 0f), new Vector3(92f, 4.4f, 92f), Vector3.zero, rimWood);

            // Sparkling ocean water plane around island
            Material waterMat = Palette.GetLit("WaterShallow", Palette.WaterShallow, 0.72f, 0.05f);
            var sea = ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanWater", new Vector3(0f, -1.10f, 0f), new Vector3(240f, 0.25f, 240f), Vector3.zero, waterMat);
            _seaPlane = sea.transform;

            // Gentle sunlit meadow patches & dirt trails connecting the two kingdoms
            BuildMeadowPatchesAndPaths(worldRoot);

            // Spawn Trees, Stone Outcrops & Wildflowers
            BuildTreesAndRocks(worldRoot);

            // Spawn Roaming Toy Deer in forest glades
            BuildWildlife(worldRoot);
        }

        private void Update()
        {
            if (_seaPlane != null)
            {
                _seaPhase += Time.deltaTime;
                _seaPlane.position = new Vector3(0f, -1.12f + Mathf.Sin(_seaPhase * 1.4f) * 0.06f, 0f);
            }
        }

        private void BuildMeadowPatchesAndPaths(Transform parent)
        {
            Material altGrass = Palette.GetLit("MeadowAlt", Palette.MeadowAlt, 0.12f, 0f, "grass");
            Material dirtMat = Palette.GetLit("DirtTrail", Palette.DirtTrail, 0.10f, 0f, "stone");

            // Diagonal scenic stepping-stone dirt trail between Blue and Red kingdoms
            for (int i = -6; i <= 6; i++)
            {
                float t = i / 6f;
                Vector3 pt = Vector3.Lerp(GameConfig.BlueTownHallPos, GameConfig.RedTownHallPos, (t + 1f) * 0.5f);
                pt.x += Mathf.Sin(t * 3.1f) * 2.5f;
                pt.y = 0.015f;
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"TrailTile_{i}", pt, new Vector3(2.8f, 0.03f, 2.2f), new Vector3(0f, i * 17f, 0f), dirtMat);
            }

            // Soft raised grass knolls & flower beds
            for (int i = 0; i < 18; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-34f, 34f), 0.02f, Random.Range(-34f, 34f));
                if (Vector3.Distance(pos, GameConfig.BlueTownHallPos) < 8f || Vector3.Distance(pos, GameConfig.RedTownHallPos) < 8f) continue;

                float r = Random.Range(3.5f, 7.5f);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"GrassKnoll_{i}", pos, new Vector3(r, 0.05f, r), Vector3.zero, altGrass);

                if (i % 2 == 0)
                {
                    AddFlowerCluster(parent, pos + new Vector3(Random.Range(-1.5f, 1.5f), 0.04f, Random.Range(-1.5f, 1.5f)));
                }
            }
        }

        private void AddFlowerCluster(Transform parent, Vector3 pos)
        {
            Material stemMat = Palette.GetLit("Stem", Palette.FoliageDeep, 0.2f, 0f);
            Material pink = Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f);
            Material yellow = Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f);
            for (int f = 0; f < 4; f++)
            {
                Vector3 off = new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "Stem", pos + off + Vector3.up * 0.08f, new Vector3(0.04f, 0.09f, 0.04f), Vector3.zero, stemMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, "Bloom", pos + off + Vector3.up * 0.19f, Vector3.one * 0.16f, Vector3.zero, f % 2 == 0 ? pink : yellow);
            }
        }

        private void BuildTreesAndRocks(Transform parent)
        {
            var nodesRoot = new GameObject("ResourceNodes").transform;
            nodesRoot.SetParent(parent, false);

            // Guarantee starter trees and stones cleanly inside BOTH Heartland zones (-24,-24) and (+24,+24)!
            Vector3[] guaranteedBlueTrees =
            {
                GameConfig.BlueTownHallPos + new Vector3(-7f, 0f, 5f),
                GameConfig.BlueTownHallPos + new Vector3(-8f, 0f, -3f),
                GameConfig.BlueTownHallPos + new Vector3(-3f, 0f, 8f),
                GameConfig.BlueTownHallPos + new Vector3(6f, 0f, -7f),
                GameConfig.BlueTownHallPos + new Vector3(-8f, 0f, -8f),
            };
            Vector3[] guaranteedRedTrees =
            {
                GameConfig.RedTownHallPos + new Vector3(7f, 0f, -5f),
                GameConfig.RedTownHallPos + new Vector3(8f, 0f, 3f),
                GameConfig.RedTownHallPos + new Vector3(3f, 0f, -8f),
                GameConfig.RedTownHallPos + new Vector3(-6f, 0f, 7f),
                GameConfig.RedTownHallPos + new Vector3(8f, 0f, 8f),
            };
            Vector3[] guaranteedStones =
            {
                GameConfig.BlueTownHallPos + new Vector3(7f, 0f, -4f),
                GameConfig.BlueTownHallPos + new Vector3(-7f, 0f, 8f),
                GameConfig.RedTownHallPos + new Vector3(-7f, 0f, 4f),
                GameConfig.RedTownHallPos + new Vector3(7f, 0f, -8f),
                new Vector3(0f, 0f, -24f),
                new Vector3(0f, 0f, 24f),
                new Vector3(-24f, 0f, 0f),
                new Vector3(24f, 0f, 0f)
            };

            foreach (Vector3 pos in guaranteedBlueTrees) SpawnTree(nodesRoot, pos);
            foreach (Vector3 pos in guaranteedRedTrees) SpawnTree(nodesRoot, pos);
            foreach (Vector3 pos in guaranteedStones) SpawnStone(nodesRoot, pos);

            // Scatter additional scenic forest groves across the island
            int attempts = 0;
            int extraTrees = 0;
            while (extraTrees < 38 && attempts < 220)
            {
                attempts++;
                Vector3 candidate = new Vector3(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
                if (!IsSpotClearForNode(candidate, 3.2f)) continue;
                SpawnTree(nodesRoot, candidate);
                extraTrees++;
            }

            int extraStones = 0;
            attempts = 0;
            while (extraStones < 8 && attempts < 120)
            {
                attempts++;
                Vector3 candidate = new Vector3(Random.Range(-34f, 34f), 0f, Random.Range(-34f, 34f));
                if (!IsSpotClearForNode(candidate, 4.0f)) continue;
                SpawnStone(nodesRoot, candidate);
                extraStones++;
            }
        }

        private bool IsSpotClearForNode(Vector3 pos, float minSpacing)
        {
            if (Vector3.Distance(pos, GameConfig.BlueTownHallPos) < 7.5f) return false;
            if (Vector3.Distance(pos, GameConfig.RedTownHallPos) < 7.5f) return false;
            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                if (Vector3.Distance(pos, ResourceNodes[i].transform.position) < minSpacing) return false;
            }
            return true;
        }

        private void SpawnTree(Transform parent, Vector3 pos)
        {
            var go = new GameObject("TreeNode");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var node = go.AddComponent<ResourceNode>();
            node.InitializeTree(Random.value > 0.4f, Random.Range(0.88f, 1.18f));
            ResourceNodes.Add(node);
        }

        private void SpawnStone(Transform parent, Vector3 pos)
        {
            var go = new GameObject("StoneOutcrop");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var node = go.AddComponent<ResourceNode>();
            node.InitializeStone(Random.Range(0.9f, 1.15f));
            ResourceNodes.Add(node);
        }

        private void BuildWildlife(Transform parent)
        {
            var deerRoot = new GameObject("Wildlife").transform;
            deerRoot.SetParent(parent, false);

            Vector3[] glades =
            {
                new Vector3(-29f, 0f, -18f), // Symmetric starter deer inside Blue Heartland Zone (0,0)
                new Vector3(-22f, 0f, 2f),   // Neutral Zone (0,1)
                new Vector3(-2f, 0f, -22f),  // Neutral Zone (1,0)
                new Vector3(-24f, 0f, 22f),  // Neutral Zone (0,2)
                new Vector3(-3f, 0f, -3f),   // Center Zone (1,1)
                new Vector3(4f, 0f, 5f),     // Center Zone (1,1)
                new Vector3(22f, 0f, -22f),  // Neutral Zone (2,0)
                new Vector3(22f, 0f, -2f),   // Neutral Zone (2,1)
                new Vector3(2f, 0f, 22f),    // Neutral Zone (1,2)
                new Vector3(29f, 0f, 18f)    // Inside Red Zone (2,2) to test Hunter zone restriction!
            };

            for (int i = 0; i < glades.Length; i++)
            {
                var go = new GameObject($"ToyDeer_{i}");
                go.transform.SetParent(deerRoot, false);
                var deer = go.AddComponent<WildlifeAgent>();
                deer.Initialize(glades[i]);
                Wildlife.Add(deer);
            }
        }
    }
}
