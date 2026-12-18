using System;
using System.Threading.Tasks;

namespace Game.Application
{
    public interface ISceneLoader
    {
        Task LoadAsync(string scene);
    }

    public sealed class ApplicationStartup
    {
        public const string Lobby = "Lobby";
        public const string City = "Expedition_City";
        private readonly ISceneLoader loader;

        public ApplicationStartup(ISceneLoader loader)
        {
            this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        public Task StartClientAsync() => loader.LoadAsync(Lobby);
        public Task StartServerAsync() => loader.LoadAsync(City);
    }
}
