using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class FoundationConfigurationTests
    {
        [System.Serializable]
        private class Definition
        {
            public string name = "";
            public string[] references = {};
            public bool noEngineReferences = false;
        }

        [Test]
        public void ProfilesRenderingAndSerializationAreValid() => FoundationValidator.Validate();

        [TestCase("LinuxClientDevelopment")]
        [TestCase("WindowsClientDevelopment")]
        [TestCase("LinuxServerDevelopment")]
        public void ProfileHasExpectedTargetScenesDefinesAndQuality(string name) =>
            Assert.IsNotNull(FoundationValidator.Profile(name));

        [Test]
        public void QualityLevelsUseAssignedForwardPipelines() => FoundationValidator.ValidateQuality();

        [Test]
        public void RuntimeReferencesAndRoleConstraintsAreValid() => FoundationValidator.ValidateAssemblies();

        [Test]
        public void ReferencesAreAcyclicAndRolesAreIsolated()
        {
            var definitions = Directory.GetFiles("Assets/_Game", "*.asmdef", SearchOption.AllDirectories)
                .Select(p => JsonUtility.FromJson<Definition>(File.ReadAllText(p))).ToDictionary(d => d.name);
            foreach (var name in new[] {"Game.Contracts", "Game.Domain", "Game.Application"})
                Assert.IsTrue(definitions[name].noEngineReferences, name);
            void Visit(string name, HashSet<string> path)
            {
                Assert.IsTrue(path.Add(name), "Cycle at " + name);
                foreach (string reference in definitions[name].references)
                {
                    if (!reference.StartsWith("Game.")) continue;
                    if (!name.StartsWith("Game.Tests."))
                        Assert.IsFalse(reference == "Game.Client" || reference == "Game.Server", name);
                    Visit(reference, path);
                }
                path.Remove(name);
            }
            foreach (string name in definitions.Keys) Visit(name, new HashSet<string>());
        }
    }
}
