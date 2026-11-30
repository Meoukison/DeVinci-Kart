using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// La colonnade « PiliersParc » posée en travers de la route avant l'arrivée bouchait le passage (6 poteaux).
    /// Au chargement du circuit, on ne garde que les 2 poteaux extérieurs : on passe entre les deux.
    /// (Modèle d'un seul tenant : on retire les triangles des 4 poteaux du milieu, visuel ET collision.)
    /// </summary>
    public static class PiliersFix
    {
        const string Prefix = "Piliers_Parc (au milieu";
        [Tooltip("Demi-largeur (repère du modèle, de -0,5 à 0,5) en dessous de laquelle les poteaux sont retirés.")]
        public static float keepOutside = .3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Apply();

        static void Apply()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith(Prefix)) continue;
                var cache = new Dictionary<Mesh, Mesh>();
                bool ok = true;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh;
                    if (!src) continue;
                    if (!src.isReadable) { ok = false; break; }
                    if (!cache.TryGetValue(src, out var cut)) cache[src] = cut = Cut(src);
                    mf.sharedMesh = cut;
                    foreach (var mc in mf.GetComponents<MeshCollider>()) mc.sharedMesh = cut;
                }
                if (!ok) Fallback(t);
                Debug.Log("[DeVinci Kart] Piliers du parc : 2 poteaux gardés (passage dégagé).");
            }
        }

        static Mesh Cut(Mesh src)
        {
            var v = src.vertices;
            var b = src.bounds;
            float half = Mathf.Max(1e-4f, b.extents.x);
            var m = Object.Instantiate(src);
            m.name = src.name + "_2poteaux";
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var tris = src.GetTriangles(sub);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    float cx = (v[tris[i]].x + v[tris[i + 1]].x + v[tris[i + 2]].x) / 3f;
                    float u = (cx - b.center.x) / half * .5f;        // -0,5 .. 0,5
                    if (Mathf.Abs(u) >= keepOutside) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
                }
                m.SetTriangles(keep, sub);
            }
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Si le maillage n'est pas lisible : on cache la colonnade et on pose 2 poteaux simples aux mêmes bords.</summary>
        static void Fallback(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Material mat = rs[0].sharedMaterial;
            foreach (var r in rs) r.enabled = false;
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 right = t.right; right.y = 0; right.Normalize();
            float halfW = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z)));
            for (int s = -1; s <= 1; s += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                p.name = "Poteau_Parc";
                p.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * .5f, b.center.z) + right * s * halfW * .85f;
                p.transform.localScale = new Vector3(b.size.y * .12f, b.size.y * .5f, b.size.y * .12f);
                if (mat) p.GetComponent<Renderer>().sharedMaterial = mat;
                p.transform.SetParent(t, true);
            }
        }
    }
}
