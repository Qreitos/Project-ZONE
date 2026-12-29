#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using UnityEngine;

namespace Net003
{
    internal sealed class AvatarView
    {
        private readonly Camera camera;
        private readonly Transform model, head;
        private float height = 1.64f, lean;

        public AvatarView(Camera camera)
        {
            this.camera = camera;
            camera.nearClipPlane = 0.035f;
        }

        public AvatarView(Transform parent)
        {
            model = new GameObject("Remote").transform;
            model.SetParent(parent, false);
            var material = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            Transform Part(PrimitiveType shape, Vector3 center, Vector3 size, Color color)
            {
                var part = GameObject.CreatePrimitive(shape);
                part.GetComponent<Collider>().enabled = false;
                part.transform.SetParent(model, false);
                part.transform.localPosition = center;
                part.transform.localScale = size;
                var renderer = part.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(block);
                return part.transform;
            }
            var jacket = new Color(0.9f, 0.35f, 0.04f);
            var dark = new Color(0.1f, 0.15f, 0.2f);
            Part(PrimitiveType.Cube, Vector3.up * 1.14f, new Vector3(.43f, .68f, .28f), jacket);
            head = Part(PrimitiveType.Sphere, Vector3.up * 1.64f, Vector3.one * .32f, dark);
            foreach (int side in new[] { -1, 1 })
            {
                Part(PrimitiveType.Cube, new Vector3(.12f * side, .4f, 0), new Vector3(.2f, .8f, .24f), dark);
                Part(PrimitiveType.Cube, new Vector3(.29f * side, 1.12f, .04f),
                    new Vector3(.13f, .63f, .16f), jacket);
            }
        }

        private void Pose(Frame state)
        {
            float target = state.Posture == 0 ? 1.64f : state.Posture == 1 ? 1.04f : 0.5f;
            height = Mathf.MoveTowards(height, target, 2.4f * Time.deltaTime);
            lean = Mathf.MoveTowards(lean, state.Lean, 7 * Time.deltaTime);
        }

        public void Look(Frame state, Vector3 correction)
        {
            Pose(state);
            var eyes = state.Feet + correction + Vector3.up * height;
            var right = Quaternion.Euler(0, state.Yaw, 0) * Vector3.right;
            float offset = lean * 0.38f;
            if (offset != 0 && Physics.SphereCast(eyes, .12f, right * Mathf.Sign(offset),
                out var hit, Mathf.Abs(offset), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset = Mathf.Sign(offset) * Mathf.Max(0, hit.distance - .01f);
            camera.transform.SetPositionAndRotation(eyes + right * offset,
                Quaternion.Euler(state.Pitch, state.Yaw, -12 * offset / .38f));
        }

        public bool Show(Frame state)
        {
            Pose(state);
            bool moved = (model.position - state.Feet).sqrMagnitude > 0.000001f;
            model.SetPositionAndRotation(state.Feet, Quaternion.Euler(0, state.Yaw, -12 * lean));
            model.localScale = new Vector3(1, height / 1.64f, 1);
            head.localRotation = Quaternion.Euler(state.Pitch, 0, 0);
            var cam = Camera.main;
            if (!moved || !cam || !cam.isActiveAndEnabled) return false;
            var point = cam.WorldToViewportPoint(head.position);
            return point.z > 0 && point.x > 0 && point.x < 1 && point.y > 0 && point.y < 1 &&
                !Physics.Linecast(cam.transform.position, head.position, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
        }
    }
}
#endif
