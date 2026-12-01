using System;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Procedural state-driven wooden-toy animator providing distinct movements for every unit job & action.
    /// </summary>
    public class ToyUnitAnimator : MonoBehaviour
    {
        private ToyUnitRig _rig;
        private UnitActionAnim _currentAnim = UnitActionAnim.Idle;
        private float _phase;
        private float _actionTimer;
        private float _prevCycleVal;
        private float _gaitBlend;
        private float _dieElapsed;
        private bool _isDead;
        private bool _subModeToggle;
        private float _subModeTimer;

        public Action<UnitActionAnim> OnActionImpact;
        public UnitActionAnim CurrentAnim => _currentAnim;

        public void Initialize(ToyUnitRig rig)
        {
            _rig = rig;
            _phase = UnityEngine.Random.Range(0f, 6.28f);
        }

        public void SetAction(UnitActionAnim anim)
        {
            if (_isDead && anim != UnitActionAnim.Die) return;
            if (_currentAnim == anim) return;

            _currentAnim = anim;
            _actionTimer = 0f;
            _prevCycleVal = 0f;

            if (anim == UnitActionAnim.Die)
            {
                _isDead = true;
                _dieElapsed = 0f;
            }
        }

        public void SetVelocityHint(float normalizedSpeed, float yawLean)
        {
            // Stored in gait blend smoothly in Update
            float target = (_currentAnim == UnitActionAnim.Walk || _currentAnim == UnitActionAnim.Carry || _currentAnim == UnitActionAnim.Stalk)
                ? Mathf.Clamp01(normalizedSpeed)
                : 0f;
            _gaitBlend = Mathf.MoveTowards(_gaitBlend, target, Time.deltaTime * 5.5f);
        }

        private void Update()
        {
            if (_rig == null || _rig.BodyPivot == null) return;

            float dt = Time.deltaTime;
            _phase += dt;
            _actionTimer += dt;
            _subModeTimer += dt;

            if (_isDead)
            {
                AnimateDie(dt);
                return;
            }

            switch (_currentAnim)
            {
                case UnitActionAnim.Idle:
                    AnimateIdle(dt);
                    break;
                case UnitActionAnim.Walk:
                    AnimateWalk(dt, false, false);
                    break;
                case UnitActionAnim.Carry:
                    AnimateWalk(dt, true, false);
                    break;
                case UnitActionAnim.Stalk:
                    AnimateWalk(dt, false, true);
                    break;
                case UnitActionAnim.HammerBuild:
                case UnitActionAnim.SawBuild:
                    AnimateBuild(dt);
                    break;
                case UnitActionAnim.ChopTree:
                    AnimateChopTree(dt);
                    break;
                case UnitActionAnim.MineStone:
                    AnimateMineStone(dt);
                    break;
                case UnitActionAnim.AimBow:
                    AnimateAimBow(dt);
                    break;
                case UnitActionAnim.ShootBow:
                    AnimateShootBow(dt);
                    break;
                case UnitActionAnim.CombatSlash:
                case UnitActionAnim.CombatParry:
                    AnimateCombat(dt);
                    break;
                case UnitActionAnim.Cheer:
                    AnimateCheer(dt);
                    break;
                case UnitActionAnim.FarmWork:
                    AnimateFarmWork(dt);
                    break;
                case UnitActionAnim.FishCast:
                    AnimateFishCast(dt);
                    break;
                case UnitActionAnim.FishWait:
                    AnimateFishWait(dt);
                    break;
                case UnitActionAnim.FishReel:
                    AnimateFishReel(dt);
                    break;
                case UnitActionAnim.ScoutInvestigate:
                    AnimateScoutInvestigate(dt);
                    break;
            }
        }

        private void AnimateIdle(float dt)
        {
            float breathe = Mathf.Sin(_phase * 2.2f);
            float glance = Mathf.Sin(_phase * 0.9f) * 18f;

            _rig.BodyPivot.localPosition = Vector3.Lerp(_rig.BodyPivot.localPosition, new Vector3(0f, breathe * 0.018f, 0f), dt * 8f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.identity, dt * 8f);
            _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.Euler(breathe * 1.5f, 0f, 0f), dt * 8f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(breathe * 3f, glance, 0f), dt * 6f);
            _rig.LeftLeg.localRotation = Quaternion.Slerp(_rig.LeftLeg.localRotation, Quaternion.identity, dt * 10f);
            _rig.RightLeg.localRotation = Quaternion.Slerp(_rig.RightLeg.localRotation, Quaternion.identity, dt * 10f);
            _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, Quaternion.Euler(-7f, 0f, 11f + breathe * 2f), dt * 8f);
            _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, Quaternion.Euler(-7f, 0f, -11f - breathe * 2f), dt * 8f);
        }

        private void AnimateWalk(float dt, bool carrying, bool stalking)
        {
            float freq = stalking ? 1.9f : (carrying ? 2.4f : 2.9f);
            float omega = _phase * freq * Mathf.PI * 2f;
            float stride = Mathf.Sin(omega);
            float bob = Mathf.Abs(Mathf.Sin(omega)) * (stalking ? 0.03f : 0.065f);
            float roll = Mathf.Cos(omega * 0.5f) * (carrying ? 6.5f : 3.5f);

            float crouchY = stalking ? -0.11f : 0f;
            float forwardLean = stalking ? 20f : (carrying ? -7f : 9f);
            float legSwing = stalking ? 26f : 38f;

            _rig.BodyPivot.localPosition = new Vector3(0f, crouchY + bob, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(forwardLean, 0f, roll), dt * 10f);
            _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.Euler(0f, stride * 5f, 0f), dt * 10f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(-forwardLean * 0.5f, 0f, 0f), dt * 8f);

            _rig.LeftLeg.localRotation = Quaternion.Euler(stride * legSwing, 0f, 0f);
            _rig.RightLeg.localRotation = Quaternion.Euler(-stride * legSwing, 0f, 0f);

            if (carrying)
            {
                _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, Quaternion.Euler(-78f, 18f, -12f), dt * 12f);
                _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, Quaternion.Euler(-78f, -18f, 12f), dt * 12f);
            }
            else if (stalking)
            {
                _rig.LeftArm.localRotation = Quaternion.Euler(-35f - stride * 12f, 10f, 8f);
                _rig.RightArm.localRotation = Quaternion.Euler(-15f + stride * 14f, 0f, -8f);
            }
            else
            {
                _rig.LeftArm.localRotation = Quaternion.Euler(-stride * 32f, 0f, 5f);
                _rig.RightArm.localRotation = Quaternion.Euler(stride * 32f, 0f, -5f);
            }
        }

        private void AnimateBuild(float dt)
        {
            if (_subModeTimer > 2.4f)
            {
                _subModeTimer = 0f;
                _subModeToggle = !_subModeToggle;
                ToyUnitFactory.SetBuilderTool(_rig, !_subModeToggle);
            }

            bool sawing = _subModeToggle || _currentAnim == UnitActionAnim.SawBuild;
            if (!sawing)
            {
                // Hammering: fast wind-up + crisp downward strike
                float t = (_phase * 2.3f) % 1f;
                float armAngle = t < 0.45f
                    ? Mathf.Lerp(15f, -118f, t / 0.45f)
                    : Mathf.Lerp(-118f, 22f, Ease.OutCubic((t - 0.45f) / 0.55f));

                if (_prevCycleVal < 0.72f && t >= 0.72f)
                {
                    OnActionImpact?.Invoke(UnitActionAnim.HammerBuild);
                }
                _prevCycleVal = t;

                float impactSquash = (t > 0.70f && t < 0.85f) ? -0.04f : 0f;
                _rig.BodyPivot.localPosition = new Vector3(0f, -0.06f + impactSquash, 0f);
                _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(14f, 0f, 0f), dt * 10f);
                _rig.Torso.localRotation = Quaternion.Euler(Mathf.Sin(t * Mathf.PI) * 10f, -8f, 0f);
                _rig.Head.localRotation = Quaternion.Euler(12f, 0f, 0f);
                _rig.LeftLeg.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                _rig.RightLeg.localRotation = Quaternion.Euler(16f, 0f, 0f);
                _rig.LeftArm.localRotation = Quaternion.Euler(-48f, 20f, -10f);
                _rig.RightArm.localRotation = Quaternion.Euler(armAngle, -8f, 0f);
            }
            else
            {
                // Sawing: forward lean + rapid reciprocating saw stroke
                float saw = Mathf.Sin(_phase * 14f);
                if (_prevCycleVal <= 0f && saw > 0f)
                {
                    OnActionImpact?.Invoke(UnitActionAnim.SawBuild);
                }
                _prevCycleVal = saw;

                _rig.BodyPivot.localPosition = new Vector3(0f, -0.08f, 0f);
                _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(22f, -14f, 0f), dt * 10f);
                _rig.Torso.localRotation = Quaternion.Euler(saw * 5f, 8f, 0f);
                _rig.Head.localRotation = Quaternion.Euler(8f, 10f, 0f);
                _rig.LeftLeg.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                _rig.RightLeg.localRotation = Quaternion.Euler(22f, 0f, 0f);
                _rig.LeftArm.localRotation = Quaternion.Euler(-60f, 22f, 0f);
                _rig.RightArm.localRotation = Quaternion.Euler(-55f + saw * 26f, 0f, 0f);
            }
        }

        private void AnimateChopTree(float dt)
        {
            float t = (_phase * 1.35f) % 1f;
            float torsoYaw;
            float armSwing;
            if (t < 0.55f)
            {
                float w = Ease.InOutQuad(t / 0.55f);
                torsoYaw = Mathf.Lerp(-22f, 38f, w);
                armSwing = Mathf.Lerp(-35f, -95f, w);
            }
            else
            {
                float s = Ease.OutCubic((t - 0.55f) / 0.45f);
                torsoYaw = Mathf.Lerp(38f, -30f, s);
                armSwing = Mathf.Lerp(-95f, -20f, s);
            }

            if (_prevCycleVal < 0.76f && t >= 0.76f)
            {
                OnActionImpact?.Invoke(UnitActionAnim.ChopTree);
            }
            _prevCycleVal = t;

            _rig.BodyPivot.localPosition = new Vector3(0f, -0.04f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(10f, 0f, 0f), dt * 10f);
            _rig.Torso.localRotation = Quaternion.Euler(6f, torsoYaw, 0f);
            _rig.Head.localRotation = Quaternion.Euler(4f, -torsoYaw * 0.4f, 0f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(-16f, 0f, 6f);
            _rig.RightLeg.localRotation = Quaternion.Euler(16f, 0f, -6f);
            _rig.LeftArm.localRotation = Quaternion.Euler(armSwing, 28f, -15f);
            _rig.RightArm.localRotation = Quaternion.Euler(armSwing, -22f, 12f);
        }

        private void AnimateMineStone(float dt)
        {
            float t = (_phase * 1.25f) % 1f;
            float armPitch;
            float bodyPitch;
            if (t < 0.55f)
            {
                float w = Ease.InOutQuad(t / 0.55f);
                armPitch = Mathf.Lerp(10f, -135f, w);
                bodyPitch = Mathf.Lerp(14f, -12f, w);
            }
            else
            {
                float s = Ease.OutCubic((t - 0.55f) / 0.45f);
                armPitch = Mathf.Lerp(-135f, 28f, s);
                bodyPitch = Mathf.Lerp(-12f, 24f, s);
            }

            if (_prevCycleVal < 0.78f && t >= 0.78f)
            {
                OnActionImpact?.Invoke(UnitActionAnim.MineStone);
            }
            _prevCycleVal = t;

            _rig.BodyPivot.localPosition = new Vector3(0f, -0.05f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(bodyPitch, 0f, 0f), dt * 12f);
            _rig.Torso.localRotation = Quaternion.identity;
            _rig.Head.localRotation = Quaternion.Euler(10f, 0f, 0f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            _rig.RightLeg.localRotation = Quaternion.Euler(18f, 0f, 0f);
            _rig.LeftArm.localRotation = Quaternion.Euler(armPitch * 0.9f, 18f, -12f);
            _rig.RightArm.localRotation = Quaternion.Euler(armPitch, -14f, 8f);
        }

        private void AnimateAimBow(float dt)
        {
            float draw = Mathf.Clamp01(_actionTimer / 0.45f);
            _rig.BodyPivot.localPosition = Vector3.Lerp(_rig.BodyPivot.localPosition, new Vector3(0f, -0.05f, 0f), dt * 10f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(4f, 65f, 0f), dt * 12f);
            _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.identity, dt * 10f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(0f, -62f, 0f), dt * 12f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(0f, 0f, 14f);
            _rig.RightLeg.localRotation = Quaternion.Euler(0f, 0f, -14f);
            // Left arm extends bow toward target (-Z/+X local due to 65° yaw)
            _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, Quaternion.Euler(-82f, -60f, 0f), dt * 12f);
            // Right arm pulls string back to cheek
            _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, Quaternion.Euler(-85f, Mathf.Lerp(-40f, 12f, draw), 0f), dt * 12f);
        }

        private void AnimateShootBow(float dt)
        {
            float recoil = Mathf.Sin(Mathf.Clamp01(_actionTimer / 0.3f) * Mathf.PI);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(-4f * recoil, 65f, 0f), dt * 14f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(0f, -62f, 0f), dt * 14f);
            _rig.LeftArm.localRotation = Quaternion.Euler(-82f - recoil * 10f, -60f, 0f);
            _rig.RightArm.localRotation = Quaternion.Euler(-75f, 35f, -20f);
        }

        private void AnimateCombat(float dt)
        {
            if (_subModeTimer > 1.8f)
            {
                _subModeTimer = 0f;
                _subModeToggle = !_subModeToggle;
            }

            float t = (_phase * 1.45f) % 1f;
            if (!_subModeToggle)
            {
                // Aggressive sword slash
                float swing = t < 0.4f
                    ? Mathf.Lerp(0f, -125f, t / 0.4f)
                    : Mathf.Lerp(-125f, 35f, Ease.OutCubic((t - 0.4f) / 0.6f));
                float twist = t < 0.4f ? -24f : 28f;

                if (_prevCycleVal < 0.62f && t >= 0.62f)
                {
                    OnActionImpact?.Invoke(UnitActionAnim.CombatSlash);
                }
                _prevCycleVal = t;

                _rig.BodyPivot.localPosition = new Vector3(0f, -0.04f, t > 0.45f && t < 0.7f ? 0.08f : 0f);
                _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(10f, 0f, 0f), dt * 12f);
                _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.Euler(8f, twist, 0f), dt * 14f);
                _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(0f, -twist * 0.5f, 0f), dt * 12f);
                _rig.LeftLeg.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                _rig.RightLeg.localRotation = Quaternion.Euler(20f, 0f, 0f);
                _rig.LeftArm.localRotation = Quaternion.Euler(-65f, 32f, -15f); // Shield raised
                _rig.RightArm.localRotation = Quaternion.Euler(swing, -15f, -18f);
            }
            else
            {
                // Shield parry & counter-thrust
                float bash = Mathf.Sin(t * Mathf.PI * 2f);
                if (_prevCycleVal <= 0f && bash > 0f)
                {
                    OnActionImpact?.Invoke(UnitActionAnim.CombatParry);
                }
                _prevCycleVal = bash;

                _rig.BodyPivot.localPosition = new Vector3(0f, -0.06f, 0f);
                _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(12f, -20f, 0f), dt * 10f);
                _rig.Torso.localRotation = Quaternion.Euler(0f, bash * 14f, 0f);
                _rig.LeftArm.localRotation = Quaternion.Euler(-85f, 42f, 0f);
                _rig.RightArm.localRotation = Quaternion.Euler(-45f + bash * 25f, -10f, 0f);
            }
        }

        private void AnimateCheer(float dt)
        {
            float hop = Mathf.Abs(Mathf.Sin(_phase * 5.2f)) * 0.24f;
            _rig.BodyPivot.localPosition = new Vector3(0f, hop, 0f);
            _rig.BodyPivot.localRotation = Quaternion.identity;
            _rig.LeftArm.localRotation = Quaternion.Euler(-150f, 0f, 18f);
            _rig.RightArm.localRotation = Quaternion.Euler(-150f, 0f, -18f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(hop > 0.1f ? -18f : 0f, 0f, 0f);
            _rig.RightLeg.localRotation = Quaternion.Euler(hop > 0.1f ? 18f : 0f, 0f, 0f);
        }

        private void AnimateFarmWork(float dt)
        {
            float t = (_phase * 1.15f) % 1f;
            float torsoYaw = t < 0.45f
                ? Mathf.Lerp(-36f, 44f, Ease.InOutQuad(t / 0.45f))
                : Mathf.Lerp(44f, -42f, Ease.OutCubic((t - 0.45f) / 0.55f));

            if (_prevCycleVal < 0.70f && t >= 0.70f)
            {
                OnActionImpact?.Invoke(UnitActionAnim.FarmWork);
            }
            _prevCycleVal = t;

            _rig.BodyPivot.localPosition = new Vector3(0f, -0.07f + Mathf.Sin(t * Mathf.PI) * 0.02f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(18f, 0f, 0f), dt * 10f);
            _rig.Torso.localRotation = Quaternion.Euler(10f, torsoYaw, 0f);
            _rig.Head.localRotation = Quaternion.Euler(12f, -torsoYaw * 0.4f, 0f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(-16f, 0f, 10f);
            _rig.RightLeg.localRotation = Quaternion.Euler(16f, 0f, -10f);
            _rig.LeftArm.localRotation = Quaternion.Euler(-52f, 22f, -12f);
            _rig.RightArm.localRotation = Quaternion.Euler(-48f, -18f + torsoYaw * 0.35f, 8f);
        }

        private void AnimateFishCast(float dt)
        {
            float u = Mathf.Clamp01(_actionTimer / 0.65f);
            float armPitch = u < 0.42f
                ? Mathf.Lerp(-40f, -130f, Ease.InOutQuad(u / 0.42f))
                : Mathf.Lerp(-130f, -46f, Ease.OutCubic((u - 0.42f) / 0.58f));

            if (_prevCycleVal < 0.68f && u >= 0.68f)
            {
                OnActionImpact?.Invoke(UnitActionAnim.FishCast);
            }
            _prevCycleVal = u;

            _rig.BodyPivot.localPosition = new Vector3(0f, -0.02f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(u < 0.42f ? -10f : 12f, 0f, 0f), dt * 12f);
            _rig.Torso.localRotation = Quaternion.Euler(u < 0.42f ? -10f : 8f, 0f, 0f);
            _rig.Head.localRotation = Quaternion.Euler(6f, 0f, 0f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(-14f, 0f, 6f);
            _rig.RightLeg.localRotation = Quaternion.Euler(14f, 0f, -6f);
            _rig.LeftArm.localRotation = Quaternion.Euler(-38f, 18f, 0f);
            _rig.RightArm.localRotation = Quaternion.Euler(armPitch, -6f, 0f);
        }

        private void AnimateFishWait(float dt)
        {
            float breathe = Mathf.Sin(_phase * 2.1f);
            float nibble = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_phase * 3.4f)), 6f) * -10f;

            _rig.BodyPivot.localPosition = new Vector3(0f, breathe * 0.015f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(4f, 0f, 0f), dt * 8f);
            _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.Euler(breathe * 2f, 0f, 0f), dt * 8f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(12f + breathe * 2f, Mathf.Sin(_phase * 0.8f) * 6f, 0f), dt * 6f);
            _rig.LeftLeg.localRotation = Quaternion.Slerp(_rig.LeftLeg.localRotation, Quaternion.Euler(-12f, 0f, 5f), dt * 8f);
            _rig.RightLeg.localRotation = Quaternion.Slerp(_rig.RightLeg.localRotation, Quaternion.Euler(12f, 0f, -5f), dt * 8f);
            _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, Quaternion.Euler(-48f, 22f, -8f), dt * 8f);
            _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, Quaternion.Euler(-50f + breathe * 3f + nibble, -12f, 0f), dt * 12f);
        }

        private void AnimateFishReel(float dt)
        {
            float u = Mathf.Clamp01(_actionTimer / 0.85f);
            float tug = Mathf.Sin(u * Mathf.PI * 3f) * 14f;
            if (_prevCycleVal < 0.35f && u >= 0.35f)
            {
                OnActionImpact?.Invoke(UnitActionAnim.FishReel);
            }
            _prevCycleVal = u;

            _rig.BodyPivot.localPosition = new Vector3(0f, -0.04f, 0f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(-15f, 0f, 0f), dt * 12f);
            _rig.Torso.localRotation = Quaternion.Euler(-10f, Mathf.Sin(u * Mathf.PI * 2f) * 10f, 0f);
            _rig.Head.localRotation = Quaternion.Euler(4f, 0f, 0f);
            _rig.LeftLeg.localRotation = Quaternion.Euler(-22f, 0f, 8f);
            _rig.RightLeg.localRotation = Quaternion.Euler(18f, 0f, -8f);
            _rig.LeftArm.localRotation = Quaternion.Euler(-85f + tug, 24f, 0f);
            _rig.RightArm.localRotation = Quaternion.Euler(-106f + tug, -12f, 0f);
        }

        private void AnimateScoutInvestigate(float dt)
        {
            // Careful frontier scouting stance: planted walking staff, slow wide horizon scan with brass spyglass held to eye
            float scan = Mathf.Sin(_phase * 1.45f);
            float headYaw = scan * 32f;
            float torsoYaw = scan * 14f;
            float breathe = Mathf.Sin(_phase * 2.1f);
            float inspectTilt = Mathf.Sin(_phase * 0.9f) * 4f;

            _rig.BodyPivot.localPosition = Vector3.Lerp(_rig.BodyPivot.localPosition, new Vector3(0f, -0.04f + breathe * 0.012f, 0f), dt * 8f);
            _rig.BodyPivot.localRotation = Quaternion.Slerp(_rig.BodyPivot.localRotation, Quaternion.Euler(8f, 0f, 0f), dt * 8f);
            _rig.Torso.localRotation = Quaternion.Slerp(_rig.Torso.localRotation, Quaternion.Euler(4f, torsoYaw, 0f), dt * 8f);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(-4f + inspectTilt, headYaw, 0f), dt * 8f);
            _rig.LeftLeg.localRotation = Quaternion.Slerp(_rig.LeftLeg.localRotation, Quaternion.Euler(-16f, 0f, 6f), dt * 10f);
            _rig.RightLeg.localRotation = Quaternion.Slerp(_rig.RightLeg.localRotation, Quaternion.Euler(16f, 0f, -6f), dt * 10f);
            _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, Quaternion.Euler(-42f, 16f, 8f), dt * 10f);
            _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, Quaternion.Euler(-118f + inspectTilt, -12f + scan * 10f, 12f), dt * 12f);
        }

        private void AnimateDie(float dt)
        {
            _dieElapsed += dt;
            float t = Ease.OutCubic(Mathf.Clamp01(_dieElapsed / 0.45f));
            _rig.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0f, 0.16f, t), 0f);
            _rig.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -88f, t), 0f, Mathf.Lerp(0f, 12f, t));
            _rig.LeftArm.localRotation = Quaternion.Euler(-35f * t, 0f, 35f * t);
            _rig.RightArm.localRotation = Quaternion.Euler(-35f * t, 0f, -35f * t);
        }
    }
}
