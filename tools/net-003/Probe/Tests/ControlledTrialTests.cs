#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;
using Game.Unity.Shared;

namespace Net003.Tests
{
    public sealed class ControlledTrialTests
    {
        [Test]
        public void TwoControllersStopFaceToFaceThenSeparateAfterInputRecovery()
        {
            var floor = new GameObject("Trial floor");
            try
            {
                var ground = floor.AddComponent<BoxCollider>();
                ground.size = new Vector3(30, 1, 10);
                ground.center = new Vector3(0, -.5f, 0);
                floor.transform.position = Vector3.up * 100;
                var bodies = new CharacterController[2];
                var motors = new CharacterMotor[2];
                var memory = new[] { new HeldMovement(), new HeldMovement() };
                var trials = new[] { new ControlledTrial(), new ControlledTrial() };
                for (int i = 0; i < 2; i++)
                {
                    var player = new GameObject("Walker");
                    player.layer = LayerMask.NameToLayer("Ignore Raycast");
                    player.transform.SetParent(floor.transform, false);
                    player.transform.localPosition = new Vector3(6 * i - 3, .02f, 0);
                    bodies[i] = player.AddComponent<CharacterController>();
                    motors[i] = new CharacterMotor(bodies[i]);
                }
                Physics.SyncTransforms();
                for (int tick = 0; tick < 130; tick++)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var command = ControlledTrial.Command(tick, i, tick);
                        bool repeated = false;
                        if (trials[i].Withhold(tick, tick, command.Valid(tick)))
                        {
                            command.Keys = 0;
                            repeated = memory[i].TryRepeat(tick, ref command);
                        }
                        else memory[i].Record(command);
                        var before = bodies[i].transform.position;
                        command.Apply(motors[i]);
                        motors[i].Step(command.Yaw, 1f / 30);
                        if ((bodies[i].collisionFlags & CollisionFlags.Sides) != 0)
                            trials[i].TouchPlayer();
                        trials[i].Step(tick, bodies[i].transform.position - before, i, repeated);
                    }
                    float separation = bodies[1].transform.position.x - bodies[0].transform.position.x;
                    Assert.Greater(separation, .5f);
                    if (tick == 80) Assert.Less(separation, .7f);
                    if (tick == 129) Assert.Greater(separation, 4f);
                }
                foreach (var trial in trials) Assert.IsTrue(trial.Passed, trial.Report);
            }
            finally
            {
                Object.DestroyImmediate(floor);
            }
        }

        [Test]
        public void CommandsApproachThenRetreat()
        {
            for (int slot = 0; slot < 2; slot++)
            {
                var forward = ControlledTrial.Command(600, slot, 94);
                var back = ControlledTrial.Command(601, slot, 95);
                Assert.IsTrue(forward.Valid(600) && back.Valid(601));
                Assert.AreEqual(slot == 0 ? 90 : 270, forward.Yaw);
                Assert.AreEqual(forward.Yaw, back.Yaw);
                Assert.AreEqual(Intent.WalkForward, forward.Keys);
                Assert.AreEqual(Intent.Back, back.Keys);
            }
        }

        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(5, false)]
        [TestCase(6, false)]
        public void RequiresFourRealCommandsTwoRepeatsTwoStopsRecoveryAndContact(int fault, bool expected)
        {
            var trial = new ControlledTrial();
            var held = new HeldMovement();
            int anchor = int.MaxValue - 2;
            Assert.IsFalse(trial.Withhold(anchor - 1, 9, true));
            Assert.IsFalse(trial.Withhold(anchor, 10, true));
            held.Record(ControlledTrial.Command(anchor, 0, 10));
            for (int i = 1; i <= 5; i++)
            {
                int tick = unchecked(anchor + i);
                bool valid = !(fault == 1 && i == 2);
                bool omit = trial.Withhold(tick, 11, valid);
                Assert.AreEqual(valid && i <= 4, omit);
                Intent neutral = default;
                bool repeated = omit && held.TryRepeat(tick, ref neutral);
                float movement = repeated || i == 5 ? 2f / 30 : 0;
                if (fault == 2 && i == 3) movement = .067f;
                if (fault == 3 && i == 5) movement = 0;
                if (fault == 4 && i == 1) repeated = false;
                float sideways = fault == 6 && i == 3 ? .067f : 0;
                trial.Step(tick, new Vector3(-movement, 0, sideways), 1, repeated);
            }
            if (fault != 5)
            {
                trial.TouchPlayer();
                trial.TouchPlayer();
                trial.Step(unchecked(anchor + 30), Vector3.zero, 1, false);
                Assert.AreEqual(1, trial.Contacts.Count);
            }
            Assert.AreEqual(expected, trial.Passed);
        }
    }
}
#endif
