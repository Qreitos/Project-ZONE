using System;
using System.Threading.Tasks;
using Game.Application;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ApplicationStartupTests
    {
        private sealed class Recorder : ISceneLoader
        {
            public string Scene { get; private set; }
            public Task LoadAsync(string scene)
            {
                Scene = scene;
                return Task.CompletedTask;
            }
        }

        [Test]
        public void StartupRejectsMissingDependencies() =>
            Assert.Throws<ArgumentNullException>(() => new ApplicationStartup(null));

        [Test]
        public async Task StartupLoadsRequestedScene()
        {
            var recorder = new Recorder();
            var startup = new ApplicationStartup(recorder);
            await startup.StartClientAsync();
            Assert.AreEqual("Lobby", recorder.Scene);
            await startup.StartServerAsync();
            Assert.AreEqual("Expedition_City", recorder.Scene);
        }
    }
}
