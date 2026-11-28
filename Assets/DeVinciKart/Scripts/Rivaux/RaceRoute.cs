using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Ligne centrale de la course (TrackRoute principale) en abscisse curviligne :
    /// projection d'une position, point / direction à une distance donnée, progression continue sur plusieurs tours.
    /// </summary>
    public class RaceRoute
    {
        public readonly TrackRoute route;
        public readonly Vector3[] p;     // points en monde
        public readonly float[] s;       // abscisse cumulée au point i
        public readonly bool closed;
        public readonly float length, halfWidth;
        readonly int segs;

        public RaceRoute(TrackRoute r)
        {
            route = r; closed = r.closed; halfWidth = r.roadHalfWidth;
            int n = r.points.Length;
            p = new Vector3[n];
            for (int i = 0; i < n; i++) p[i] = r.transform.TransformPoint(r.points[i]);
            segs = closed ? n : n - 1;
            s = new float[n + 1];
            for (int i = 0; i < segs; i++) s[i + 1] = s[i] + Vector3.Distance(p[i], p[(i + 1) % n]);
            length = s[segs];
        }

        /// <summary>Projette pos sur la route. hint : segment de départ (−1 = recherche complète).</summary>
        public float Project(Vector3 pos, ref int hint, out float lateral, out float dist)
        {
            int n = p.Length;
            int from = 0, to = segs;
            if (hint >= 0) { from = hint - 25; to = hint + 60; }
            float best = float.MaxValue, bestS = 0, bestLat = 0; int bestSeg = Mathf.Max(0, hint);
            for (int k = from; k < to; k++)
            {
                int i = k;
                if (closed) i = ((i % segs) + segs) % segs;
                else if (i < 0 || i >= segs) continue;
                Vector3 a = p[i], b = p[(i + 1) % n];
                Vector3 ab = b - a; ab.y = 0;
                float l2 = ab.sqrMagnitude; if (l2 < 1e-5f) continue;
                Vector3 ap = pos - a; ap.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / l2);
                Vector3 c = Vector3.Lerp(a, b, t);
                Vector3 d = pos - c;
                float dy = Mathf.Abs(d.y); d.y = 0;
                float score = d.sqrMagnitude + (dy > 3f ? 400f + dy * dy * 4f : 0f);   // viaduc / route en dessous
                if (score < best)
                {
                    best = score; bestSeg = i; bestS = s[i] + t * Mathf.Sqrt(l2);
                    Vector3 right = Vector3.Cross(Vector3.up, ab / Mathf.Sqrt(l2));
                    bestLat = Vector3.Dot(d, right);
                }
            }
            dist = Mathf.Sqrt(best);
            // trop loin de l'indice connu : recherche complète (téléportation, repêchage)
            if (hint >= 0 && dist > 18f) { int h = -1; float r = Project(pos, ref h, out lateral, out dist); hint = h; return r; }
            hint = bestSeg; lateral = bestLat;
            return bestS;
        }

        int SegAt(float d, out float t)
        {
            if (closed) { d %= length; if (d < 0) d += length; }
            else d = Mathf.Clamp(d, 0, length);
            int lo = 0, hi = segs - 1;
            while (lo < hi) { int m = (lo + hi + 1) / 2; if (s[m] <= d) lo = m; else hi = m - 1; }
            float segLen = Mathf.Max(1e-4f, s[lo + 1] - s[lo]);
            t = Mathf.Clamp01((d - s[lo]) / segLen);
            return lo;
        }

        /// <summary>Point de la ligne centrale à l'abscisse d (prolongé tout droit après la fin d'une route ouverte).</summary>
        public Vector3 PointAt(float d)
        {
            if (!closed && d > length) return p[p.Length - 1] + DirAt(length) * (d - length);
            if (!closed && d < 0) return p[0] + DirAt(0) * d;
            int i = SegAt(d, out float t);
            return Vector3.Lerp(p[i], p[(i + 1) % p.Length], t);
        }

        public Vector3 DirAt(float d)
        {
            int i = SegAt(d, out _);
            Vector3 v = p[(i + 1) % p.Length] - p[i]; v.y = 0;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        public Vector3 RightAt(float d) => Vector3.Cross(Vector3.up, DirAt(d));

        /// <summary>Angle (degrés) dont la route tourne entre d et d + ahead.</summary>
        public float TurnAhead(float d, float ahead) => Vector3.Angle(DirAt(d), DirAt(d + ahead));
    }

    /// <summary>Suivi de progression d'un kart (tours compris pour une route fermée).</summary>
    public class RouteProgress
    {
        public int hint = -1, laps;
        public float s, lateral, dist, total;
        bool started;

        public void Update(RaceRoute r, Vector3 pos)
        {
            float ns = r.Project(pos, ref hint, out lateral, out dist);
            if (r.closed && started)
            {
                if (s > r.length * .75f && ns < r.length * .25f) laps++;
                else if (s < r.length * .25f && ns > r.length * .75f) laps--;
            }
            s = ns; started = true;
            total = laps * r.length + s;
        }

        /// <summary>Aligne le compteur de tours pour que la progression soit la plus proche de reference (départ de part et d'autre de la ligne).</summary>
        public void AlignTo(RaceRoute r, float reference)
        {
            if (!r.closed) return;
            laps = Mathf.RoundToInt((reference - s) / r.length);
            total = laps * r.length + s;
        }
    }
}
