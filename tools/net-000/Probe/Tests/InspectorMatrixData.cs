#if UNITY_EDITOR
using Fusion;
using UnityEngine;

namespace Net000.Tests
{
    internal sealed class InspectorMatrixData : ScriptableObject
    {
        public string[] Layers = { "A", "B" };
        [LayerMatrix(nameof(Layers))] public int[] Matrix = { 0, 0 };
    }
}
#endif
