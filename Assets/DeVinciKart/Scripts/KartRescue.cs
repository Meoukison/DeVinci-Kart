using System;
using System.Collections;
using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Repêchage façon Mario Kart : quand le kart du joueur doit être remis sur la piste, Lakitu descend,
    /// l'accroche au bout de sa ligne, le soulève, le dépose sur la piste et repart. Pas d'écran noir.
    /// Après un saut raté, le kart est déposé après le trou (première route praticable plus loin).
    /// Branché sur KartMotor.BeginReset : tout retour sur la piste du joueur passe par ici.
    /// </summary>
    public class KartRescue : MonoBehaviour
    {
        [Header("Trajet")]
        [Tooltip("Hauteur (m) à laquelle Lakitu soulève le kart.")]
        public float liftHeight = 2.2f;
        [Tooltip("Vitesse (m/s) du transport vers la piste.")]
        public float carrySpeed = 10f;
        [Tooltip("Distance (m) cherchée le long de la piste pour trouver la route après un trou.")]
        public float searchAhead = 45f;

        [Header("Lakitu")]
        [Tooltip("Hauteur (m) de Lakitu au-dessus du kart pendant le repêchage.")]
        public float lakituAbove = 1.9f;
        [Tooltip("Décalage (m) de Lakitu vers l'avant du kart, pour qu'on le voie.")]
        public float lakituAhead = 4f;

        KartMotor motor;
        GameObject lakitu;
        LineRenderer line;
        bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => KartMotor.RescueHandler = Handle;

        static bool Handle(KartMotor kart)
        {
            if (!kart || !kart.Body || !kart.input || kart.input.useExternalInput) return false;   // karts IA : retour instantané d'origine
            var rescue = kart.GetComponent<KartRescue>();
            if (!rescue) rescue = kart.gameObject.AddComponent<KartRescue>();
            return rescue.Begin();
        }

        void Awake() => motor = GetComponent<KartMotor>();

        public bool Begin()
        {
            if (busy) return true;
            if (!motor || !motor.Body) return false;
            StartCoroutine(Run());
            return true;
        }

        IEnumerator Run()
        {
            busy = true;
            var body = motor.Body;
            bool fell = !motor.Grounded || body.position.y < motor.SafePose.position.y - 2f;
            motor.Rescuing = true;
            motor.ClearForRescue();
            motor.Notify("LAKITU !");
            bool gravity = body.useGravity, collisions = body.detectCollisions;
            body.useGravity = false;
            body.detectCollisions = false;

            Pose target = FindTarget(motor.SafePose, fell);
            Vector3 start = body.position;
            Quaternion startYaw = Yaw(body.rotation), endYaw = Yaw(target.rotation);
            EnsureLakitu();

            // 1. Lakitu descend au-dessus du kart.
            Vector3 high = start + Vector3.up * (lakituAbove + 14f);
            yield return Animate(.8f, u => { Hold(start, startYaw); PlaceLakitu(Vector3.Lerp(high, LakituSpot(start, startYaw), Smooth(u)), start, false); });
            // 2. Il accroche le kart et le soulève.
            Vector3 lifted = start + Vector3.up * liftHeight;
            yield return Animate(.6f, u => { var p = Vector3.Lerp(start, lifted, Smooth(u)); Hold(p, startYaw); PlaceLakitu(LakituSpot(p, startYaw), p, true); });
            // 3. Transport jusqu'au-dessus de la piste, en arc doux.
            Vector3 over = target.position + Vector3.up * liftHeight;
            float distance = Vector3.Distance(lifted, over);
            float duration = Mathf.Clamp(distance / Mathf.Max(1f, carrySpeed), .6f, 2.4f);
            float arc = Mathf.Min(3f, distance * .12f);
            yield return Animate(duration, u =>
            {
                float e = Smooth(u);
                var p = Vector3.Lerp(lifted, over, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * arc;
                var q = Quaternion.Slerp(startYaw, endYaw, e);
                Hold(p, q); PlaceLakitu(LakituSpot(p, q), p, true);
            });
            // 4. Dépose sur la piste.
            yield return Animate(.55f, u => { var p = Vector3.Lerp(over, target.position, Smooth(u)); Hold(p, endYaw); PlaceLakitu(LakituSpot(p, endYaw), p, true); });

            body.useGravity = gravity;
            body.detectCollisions = collisions;
            body.linearVelocity = Vector3.zero;
            motor.SetCheckpoint(target.position, target.rotation);
            motor.Rescuing = false;
            busy = false;
            motor.Notify("BACK ON TRACK");

            // 5. Lakitu repart.
            if (line) line.enabled = false;
            Vector3 from = lakitu.transform.position, away = from + Vector3.up * 16f + endYaw * Vector3.right * 8f;
            yield return Animate(.9f, u => { if (lakitu) lakitu.transform.position = Vector3.Lerp(from, away, u * u); });
            if (lakitu) lakitu.SetActive(false);
        }

        // ---------------------------------------------------------------- point de reprise

        Pose FindTarget(Pose safe, bool fell)
        {
            var route = ClosestRoute(safe.position);
            bool safeOk = Ground(safe.position, out float safeY);
            if (!route) return new Pose(Lift(safe.position, safeOk ? safeY : safe.position.y), Yaw(safe.rotation));

            // On avance le long de la piste depuis le dernier point sûr. Si on traverse un trou (saut raté),
            // on dépose le kart à la première route praticable après le trou.
            bool sawGap = !safeOk;
            Pose firstValid = default; bool anyValid = false;
            for (float s = 2f; s <= searchAhead; s += 2f)
            {
                if (!PointAlong(route, safe.position, s, out Vector3 p, out Quaternion dir)) break;
                bool ok = Ground(p, out float y);
                if (!ok) { sawGap = true; continue; }
                if (!anyValid) { firstValid = new Pose(Lift(p, y), dir); anyValid = true; }
                if (sawGap && fell) return new Pose(Lift(p, y), dir);
                if (!fell) break;
            }
            if (safeOk) return new Pose(Lift(safe.position, safeY), Yaw(safe.rotation));
            return anyValid ? firstValid : new Pose(Lift(safe.position, safe.position.y), Yaw(safe.rotation));
        }

        static Vector3 Lift(Vector3 p, float groundY) => new Vector3(p.x, groundY + .15f, p.z);

        static TrackRoute ClosestRoute(Vector3 p)
        {
            TrackRoute best = null; float bestScore = float.PositiveInfinity;
            foreach (var r in TrackRoute.All)
            {
                if (!r || !r.ClosestPose(p, out Pose pose, out float d)) continue;
                float score = d + (r.alternative ? 2f : 0f) + (Mathf.Abs(pose.position.y - p.y) < 2f ? 0f : 30f);
                if (score < bestScore) { bestScore = score; best = r; }
            }
            return best;
        }

        /// <summary>Point de la ligne centrale situé « distance » mètres plus loin (sens de la course) que le point le plus proche de « from ».</summary>
        static bool PointAlong(TrackRoute route, Vector3 from, float distance, out Vector3 point, out Quaternion direction)
        {
            point = from; direction = Quaternion.identity;
            var pts = route.points;
            if (pts == null || pts.Length < 2) return false;
            int n = pts.Length, segments = route.closed ? n : n - 1;
            Vector3 W(int i) => route.transform.TransformPoint(pts[((i % n) + n) % n]);
            int best = 0; float bestT = 0, bestD = float.PositiveInfinity;
            for (int k = 0; k < segments; k++)
            {
                Vector3 a = W(k), b = W(k + 1), flat = Vector3.ProjectOnPlane(b - a, Vector3.up);
                if (flat.sqrMagnitude < 1e-4f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(from - a, Vector3.up), flat) / flat.sqrMagnitude);
                float d = Vector3.ProjectOnPlane(from - Vector3.Lerp(a, b, t), Vector3.up).magnitude;
                if (d < bestD) { bestD = d; best = k; bestT = t; }
            }
            float left = distance;
            int seg = best; float tt = bestT;
            for (int guard = 0; guard < segments + 1; guard++)
            {
                if (!route.closed && seg >= n - 1) return false;
                Vector3 a = W(seg), b = W(seg + 1);
                float length = Vector3.Distance(a, b), remaining = length * (1 - tt);
                if (remaining >= left && length > 1e-4f)
                {
                    point = Vector3.Lerp(a, b, tt + left / length);
                    direction = Quaternion.LookRotation(Vector3.ProjectOnPlane(b - a, Vector3.up).normalized, Vector3.up);
                    return true;
                }
                left -= remaining; seg++; tt = 0;
            }
            return false;
        }

        /// <summary>Y a-t-il une route (sol plat) sous ce point de la ligne centrale ?</summary>
        bool Ground(Vector3 p, out float y)
        {
            y = p.y;
            float best = float.PositiveInfinity; bool found = false;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y < .6f || hit.collider.GetComponentInParent<KartMotor>()) continue;
                if (Mathf.Abs(hit.point.y - p.y) > 1.6f) continue;
                if (hit.distance < best) { best = hit.distance; y = hit.point.y; found = true; }
            }
            return found;
        }

        // ---------------------------------------------------------------- animation

        void Hold(Vector3 position, Quaternion rotation)
        {
            var body = motor.Body;
            body.position = position; body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
        }

        Vector3 LakituSpot(Vector3 kart, Quaternion yaw) => kart + Vector3.up * lakituAbove + yaw * Vector3.forward * lakituAhead;

        void PlaceLakitu(Vector3 position, Vector3 kart, bool hooked)
        {
            if (!lakitu) return;
            lakitu.transform.position = position + Vector3.up * Mathf.Sin(Time.time * 3f) * .08f;
            var cam = Camera.main;
            Vector3 look = Vector3.ProjectOnPlane((cam ? cam.transform.position : kart) - position, Vector3.up);
            if (look.sqrMagnitude > .01f) lakitu.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            if (line)
            {
                line.enabled = hooked;
                line.SetPosition(0, position);
                line.SetPosition(1, kart + motor.transform.forward * 1.1f + Vector3.up * .45f);   // accroché à l'avant du kart, hors du champ de vision du pilote
            }
        }

        void EnsureLakitu()
        {
            if (lakitu) { lakitu.SetActive(true); return; }
            var source = FindAnyObjectByType<LakituStartLights>(FindObjectsInactive.Include);
            if (source)
            {
                // Copie inactive : les scripts du Lakitu du départ ne doivent pas se lancer sur la copie.
                var holder = new GameObject("Lakitu holder");
                holder.SetActive(false);
                lakitu = Instantiate(source.gameObject, holder.transform);
                foreach (var mb in lakitu.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
                foreach (var c in lakitu.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                foreach (var l in lakitu.GetComponentsInChildren<Light>(true)) l.enabled = false;
                foreach (var a in lakitu.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
                foreach (var r in lakitu.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                lakitu.transform.SetParent(null, false);
                lakitu.transform.localScale = source.transform.lossyScale;
                Destroy(holder);
                lakitu.SetActive(true);
            }
            else
            {
                lakitu = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(lakitu.GetComponent<Collider>());
                lakitu.transform.localScale = Vector3.one * .8f;
            }
            lakitu.name = "Lakitu (repêchage)";
            line = new GameObject("Ligne de pêche").AddComponent<LineRenderer>();
            line.transform.SetParent(lakitu.transform, false);
            line.positionCount = 2;
            line.widthMultiplier = .025f;
            line.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            line.sharedMaterial = new Material(shader) { color = new Color(.92f, .92f, .92f) };
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static IEnumerator Animate(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1f);
        }

        static float Smooth(float u) => u * u * (3f - 2f * u);
        static Quaternion Yaw(Quaternion q) => Quaternion.Euler(0f, q.eulerAngles.y, 0f);

        void OnDestroy() { if (lakitu) Destroy(lakitu); }
    }
}
