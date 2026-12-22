#if UNITY_EDITOR
using System;
using System.Reflection;
using Fusion;
using Fusion.Photon.Realtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net000.Tests
{
    public sealed class EditorImportTests
    {
        [Test]
        public void FusionSettingsAreImportedAndLayerMatrixIsBound()
        {
            const string root = "Assets/Photon/Fusion/Resources/";
            var config = AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(
                root + "NetworkProjectConfig.fusion");
            Assert.IsTrue(config != null);
            Assert.IsNotNull(config.Config);
            CollectionAssert.Contains(config.Config.AssembliesToWeave, "PhotonVoice.Fusion");
            var app = AssetDatabase.LoadAssetAtPath<PhotonAppSettings>(root + "PhotonAppSettings.asset");
            Assert.IsTrue(app != null);

            // Trigger static initialization in the real Editor assembly, even on a warm import.
            var type = Type.GetType("Fusion.Editor.UnityInternal+LayerMatrixGUI, Fusion.Unity.Editor", true);
            var field = type.GetField("_Draw", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            var draw = (Delegate)field.GetValue(null);
            Assert.IsNotNull(draw);
            var parameters = draw.GetType().GetMethod("Invoke").GetParameters();
            Assert.AreEqual(4, parameters.Length);
            Assert.AreEqual(typeof(GUIContent), parameters[0].ParameterType);
            Assert.AreEqual(typeof(UnityEngine.Object), parameters[1].ParameterType);
            Assert.AreEqual("GetValueFunc", parameters[2].ParameterType.Name);
            Assert.AreEqual("SetValueFunc", parameters[3].ParameterType.Name);
        }

        [Test]
        public void VoiceIntegrationAndNetworkObjectWereWeaved()
        {
            var behaviour = Type.GetType("Photon.Voice.Fusion.VoiceNetworkObject, PhotonVoice.Fusion", true);
            Assert.IsTrue(behaviour.Assembly.IsDefined(typeof(NetworkAssemblyWeavedAttribute), false));
            Assert.IsTrue(behaviour.IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));
        }
    }
}
#endif
