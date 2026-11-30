using UnityEngine;

namespace KartLab
{
    /// <summary>
    /// Banane lancée devant le kart : vole en cloche en tournant, puis se pose sur la piste et devient un piège.
    /// Pendant le vol elle ne touche personne (pas même le lanceur qui roule dessous).
    /// </summary>
    public class ThrownBanana : MonoBehaviour
    {
        Vector3 from, to;
        float duration, t0, height;
        Collider[] colliders;
        KartTrap trap;

        public static void Launch(GameObject banana, Vector3 target, float duration)
        {
            var tb = banana.AddComponent<ThrownBanana>();
            tb.from = banana.transform.position;
            tb.duration = Mathf.Max(.2f, duration);
            tb.t0 = Time.time;
            tb.to = target;
            // point de chute posé sur le sol
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(target + Vector3.up * 4f, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance < best && hit.normal.y > .5f && !hit.collider.GetComponentInParent<KartMotor>()) { best = hit.distance; tb.to = hit.point + Vector3.up * .04f; }
            tb.height = 2.2f + Vector3.Distance(tb.from, tb.to) * .08f;
            tb.colliders = banana.GetComponentsInChildren<Collider>();
            foreach (var c in tb.colliders) c.enabled = false;
            tb.trap = banana.GetComponent<KartTrap>();
            if (tb.trap) tb.trap.enabled = false;
        }

        void Update()
        {
            float u = Mathf.Clamp01((Time.time - t0) / duration);
            Vector3 p = Vector3.Lerp(from, to, u) + Vector3.up * (4f * height * u * (1f - u));
            transform.position = p;
            transform.Rotate(0f, 720f * Time.deltaTime, 0f, Space.World);
            if (u < 1f) return;
            transform.position = to;
            foreach (var c in colliders) if (c) c.enabled = true;
            if (trap) trap.enabled = true;
            Destroy(this);
        }
    }
}
