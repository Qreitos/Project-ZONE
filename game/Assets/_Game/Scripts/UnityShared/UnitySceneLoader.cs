using Game.Application;
using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Unity.Shared
{
    public sealed class UnitySceneLoader : ISceneLoader
    {
        private bool loading;

        public async Task LoadAsync(string scene)
        {
            if (loading) throw new InvalidOperationException("Scene transition already in progress");
            loading = true;
            try
            {
                var operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single)
                    ?? throw new InvalidOperationException($"Cannot load {scene}");
                await operation;
                if (SceneManager.GetActiveScene().name != scene)
                    throw new InvalidOperationException($"Scene activation failed: {scene}");
            }
            finally
            {
                loading = false;
            }
        }

        public static async void Launch(Func<Task> start)
        {
            try
            {
                await start();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (!UnityEngine.Application.isEditor) UnityEngine.Application.Quit(1);
            }
        }
    }
}
