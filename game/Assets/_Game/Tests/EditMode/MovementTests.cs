using Game.Domain;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class MovementTests
    {
        [Test]
        public void DiagonalsAndOpposingKeysDoNotAddSpeed()
        {
            var state = new MovementState();
            state.SetHeld(forward: true, right: true);
            Assert.AreEqual(1, state.Strafe * state.Strafe + state.Forward * state.Forward, 0.0001);
            Assert.Greater(state.Strafe, 0);
            Assert.Greater(state.Forward, 0);
            state.SetHeld(forward: true, back: true, right: true);
            Assert.AreEqual(0, state.Forward);
            Assert.AreEqual(1, state.Strafe);
            state.SetHeld(left: true, right: true, sprint: true);
            Assert.AreEqual(0, state.Speed);
        }

        [Test]
        public void SprintTemporarilyOverridesWalkAndRun()
        {
            var state = new MovementState();
            state.SetHeld(forward: true);
            float walk = state.Speed;
            Assert.Greater(walk, 0);
            state.SetHeld(forward: true, sprint: true);
            float sprint = state.Speed;
            state.SetHeld(forward: true);
            Assert.AreEqual(walk, state.Speed);
            state.ToggleRun();
            float run = state.Speed;
            Assert.Greater(run, walk);
            Assert.Greater(sprint, run);
            state.SetHeld(forward: true, sprint: true);
            Assert.AreEqual(sprint, state.Speed);
            state.SetHeld(forward: true);
            Assert.AreEqual(run, state.Speed);
            state.ToggleRun();
            Assert.AreEqual(walk, state.Speed);
        }

        [TestCase(Stance.Standing, Stance.Crouched, Stance.Crouched)]
        [TestCase(Stance.Standing, Stance.Prone, Stance.Prone)]
        [TestCase(Stance.Crouched, Stance.Crouched, Stance.Standing)]
        [TestCase(Stance.Crouched, Stance.Prone, Stance.Prone)]
        [TestCase(Stance.Prone, Stance.Crouched, Stance.Crouched)]
        [TestCase(Stance.Prone, Stance.Prone, Stance.Standing)]
        public void PostureOnlyChangesWithClearance(Stance start, Stance key, Stance expected)
        {
            var state = new MovementState();
            if (start != Stance.Standing) state.TogglePosture(start, _ => true);
            state.TogglePosture(key, _ => false);
            Assert.AreEqual(start, state.Posture);
            state.TogglePosture(key, _ => true);
            Assert.AreEqual(expected, state.Posture);
        }

        [Test]
        public void LowPosturesLimitSpeedWithoutLosingSelectedPace()
        {
            var state = new MovementState();
            state.ToggleRun();
            state.SetHeld(forward: true);
            float run = state.Speed;
            state.SetHeld(forward: true, sprint: true);
            state.TogglePosture(Stance.Crouched, _ => true);
            float crouch = state.Speed;
            state.TogglePosture(Stance.Prone, _ => true);
            Assert.Greater(crouch, state.Speed);
            Assert.Greater(state.Speed, 0);
            Assert.Less(crouch, run);
            state.SetHeld(forward: true);
            state.TogglePosture(Stance.Prone, _ => true);
            Assert.AreEqual(run, state.Speed);
        }

        [Test]
        public void ClearingHeldInputReleasesMovementAndLean()
        {
            var state = new MovementState();
            state.SetHeld(leanLeft: true, leanRight: true);
            Assert.AreEqual(0, state.Lean);
            state.SetHeld(forward: true, sprint: true, leanLeft: true);
            Assert.AreEqual(-1, state.Lean);
            state.SetHeld();
            Assert.AreEqual(0, state.Lean);
            Assert.AreEqual(0, state.Speed);
        }
    }
}
