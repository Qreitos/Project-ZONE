#if UNITY_EDITOR || (ZONE_DEVELOPMENT_SMOKE && !UNITY_SERVER)
using UnityEngine;

namespace Net005
{
    public static class ShotDiagnostics
    {
        public static string Check(int count, Receipt reply, int id, Outcome expected,
            bool visibleAfterStop, int frames, bool cancelled)
        {
            if (count != 1) return "Count";
            if (reply.Result != expected) return "Result";
            if (reply.Id != id) return "Id";
            if (visibleAfterStop) return "StillActive";
            if (frames <= 0) return "NoFrame";
            if ((expected == Outcome.Empty || expected == Outcome.Dead) && !cancelled)
                return "NotCancelled";
            return "OK";
        }
    }

    // One reusable local effect. It never writes to the simulated avatar or records hits.
    public sealed class ShotEffect : System.IDisposable
    {
        private readonly GameObject tracer;
        private readonly AudioSource sound;
        private readonly Renderer renderer;
        private Vector3 origin, direction;
        private float time;
        public float Age => Time.unscaledTime - time;
        public bool Visible => tracer.activeInHierarchy;
        public bool InView(Camera camera)
        {
            if (!Visible || !renderer.enabled || !renderer.isVisible) return false;
            var point = camera.WorldToViewportPoint(renderer.bounds.center);
            return point.z > 0 && point.x > 0 && point.x < 1 && point.y > 0 && point.y < 1;
        }
        public int Predictions { get; private set; }

        public ShotEffect(Material material)
        {
            tracer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tracer.GetComponent<Collider>().enabled = false;
            tracer.name = "NET005 predicted tracer";
            renderer = tracer.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            var color = new MaterialPropertyBlock();
            color.SetColor("_BaseColor", new Color(6, 3, .2f));
            renderer.SetPropertyBlock(color);
            sound = tracer.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            var noise = new System.Random(5);
            var samples = new float[2205];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = (float)(noise.NextDouble() - .5) * .32f * Mathf.Exp(-i / 400f);
            sound.clip = AudioClip.Create("NET005 test impulse", samples.Length, 1, 22050, false);
            sound.clip.SetData(samples, 0);
            tracer.SetActive(false);
        }

        public void Predict(Vector3 feet, Shot shot)
        {
            Predictions++;
            origin = feet + Vector3.up * 1.35f;
            direction = Quaternion.Euler(shot.Pitch, shot.Yaw, 0) * Vector3.forward;
            time = Time.unscaledTime;
            tracer.transform.rotation = Quaternion.LookRotation(direction);
            tracer.SetActive(true);
            Animate();
            sound.Play();
        }

        public void Animate()
        {
            if (!Visible) return;
            float elapsed = Time.unscaledTime - time;
            if (elapsed >= Trajectory.Lifetime / 30f) { Stop(); return; }
            tracer.transform.position = Trajectory.Position(origin, direction, elapsed + .025f);
            tracer.transform.localScale = new Vector3(.045f, .045f, .38f);
        }

        public bool Stop()
        {
            bool cancelled = Visible && Time.unscaledTime - time < Trajectory.Lifetime / 30f;
            tracer.SetActive(false);
            return cancelled;
        }

        public void Dispose()
        {
            Object.Destroy(sound.clip);
            Object.Destroy(tracer);
        }
    }
}
#endif
