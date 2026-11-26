using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Boîte à objets façon Mario Kart 8 : cube de verre arrondi irisé (shader DeVinciKart/ItemBoxVerre)
    /// avec un « ? » lumineux au centre (Resources/ItemBox/Interrogation.glb).
    /// Le composant se pose sur la zone (TrackZone), qui garde la prise d'objet, la rotation, le flottement
    /// et la réapparition. Ici : construction du visuel, léger basculement du cube, éclats quand on la prend.
    /// </summary>
    public class ItemBoxMK8 : MonoBehaviour
    {
        public const string RootName = "BoiteMK8";
        const string ShaderVerre = "ItemBox/ItemBoxVerre";
        const string ShaderInterrogation = "ItemBox/ItemBoxInterrogation";
        const string ModeleInterrogation = "ItemBox/Interrogation";

        [Tooltip("Visuel suivi (celui que TrackZone cache pendant la réapparition).")]
        public Transform visual;
        Transform glass, question;
        bool wasVisible = true;
        float phase;

        static Mesh roundedCube;
        static Material glassMaterial, questionMaterial;

        /// <summary>Construit la boîte dans <paramref name="parent"/> (côté du cube en mètres). Renvoie la racine, ou null si les shaders manquent.</summary>
        public static Transform Build(Transform parent, float size)
        {
            if (!LoadMaterials()) return null;
            var root = new GameObject(RootName).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * size;

            var g = new GameObject("Verre");
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = RoundedCube();
            var gr = g.AddComponent<MeshRenderer>();
            gr.sharedMaterial = glassMaterial;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;

            var prefab = Resources.Load<GameObject>(ModeleInterrogation);
            if (prefab)
            {
                var q = Instantiate(prefab, root, false);
                q.name = "Interrogation";
                q.transform.localScale = Vector3.one * .5f;   // le modèle fait 1 de haut : la moitié du cube
                foreach (var c in q.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in q.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = questionMaterial;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            return root;
        }

        static bool LoadMaterials()
        {
            if (glassMaterial && questionMaterial) return true;
            var sv = Resources.Load<Shader>(ShaderVerre);
            var sq = Resources.Load<Shader>(ShaderInterrogation);
            if (!sv || !sq || !sv.isSupported || !sq.isSupported) { Debug.LogWarning("[DeVinci Kart] Shaders de la boîte MK8 introuvables ou non pris en charge."); return false; }
            glassMaterial = new Material(sv) { name = "BoiteMK8_Verre", enableInstancing = true };
            questionMaterial = new Material(sq) { name = "BoiteMK8_Interrogation", enableInstancing = true };
            return true;
        }

        void Start()
        {
            phase = Random.value * 10f;
            if (!visual) return;
            var root = visual.Find(RootName);
            if (!root) return;
            glass = root.Find("Verre");
            question = root.Find("Interrogation");
        }

        void Update()
        {
            if (!visual) return;
            bool visible = visual.gameObject.activeSelf;   // TrackZone désactive le visuel quand un kart prend la boîte
            if (wasVisible && !visible && glass) Shatter(glass);
            wasVisible = visible;
            if (!visible) return;

            float t = Time.time + phase;
            // TrackZone fait déjà tourner le visuel autour de la verticale : le cube bascule en plus, le « ? » reste droit.
            if (glass) glass.localRotation = Quaternion.Euler(22f * Mathf.Sin(t * .9f), t * 30f, 22f * Mathf.Cos(t * .7f));
            if (question)
            {
                question.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 1.7f) * 25f, 0);
                question.localScale = Vector3.one * (.5f + .025f * Mathf.Sin(t * 4f));
            }
        }

        /// <summary>Éclats de verre qui partent dans toutes les directions puis disparaissent.</summary>
        void Shatter(Transform source)
        {
            if (!glassMaterial) return;
            Vector3 center = source.position;
            float size = source.lossyScale.x;
            var burst = new GameObject("Eclats_BoiteMK8");
            burst.transform.position = center;
            var mesh = ShardMesh();
            for (int i = 0; i < 14; i++)
            {
                var s = new GameObject("Eclat");
                s.transform.SetParent(burst.transform, false);
                Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * .8f + .2f;
                s.transform.position = center + dir * size * .3f;
                s.transform.rotation = Random.rotation;
                s.transform.localScale = Vector3.one * size * Random.Range(.18f, .32f);
                s.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = s.AddComponent<MeshRenderer>();
                r.sharedMaterial = glassMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var shard = s.AddComponent<ItemBoxShard>();
                shard.velocity = dir.normalized * Random.Range(4f, 7f) * size;
                shard.spin = Random.insideUnitSphere * 720f;
            }
            Destroy(burst, 1f);
        }

        // ------------------------------------------------------------------ maillages

        /// <summary>Cube arrondi de côté 1, UV de 0 à 1 sur chaque face (pour les pois).</summary>
        static Mesh RoundedCube()
        {
            if (roundedCube) return roundedCube;
            const int n = 10;          // subdivisions par face
            const float radius = .16f; // arrondi des arêtes (cube de demi-côté 0,5)
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in normals)
            {
                Vector3 u = Mathf.Abs(f.y) > .5f ? Vector3.right : Vector3.Cross(Vector3.up, f);
                Vector3 v = Vector3.Cross(f, u);
                int start = verts.Count;
                for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float a = i / (float)n, b = j / (float)n;
                    Vector3 p = f * .5f + u * (a - .5f) + v * (b - .5f);
                    float inner = .5f - radius;
                    Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner, inner), Mathf.Clamp(p.y, -inner, inner), Mathf.Clamp(p.z, -inner, inner));
                    Vector3 nn = (p - c).normalized;
                    verts.Add(c + nn * radius);
                    norms.Add(nn);
                    uvs.Add(new Vector2(a, b));
                }
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int k = start + j * (n + 1) + i;
                    tris.Add(k); tris.Add(k + n + 1); tris.Add(k + 1);
                    tris.Add(k + 1); tris.Add(k + n + 1); tris.Add(k + n + 2);
                }
            }
            roundedCube = new Mesh { name = "BoiteMK8_CubeArrondi" };
            roundedCube.SetVertices(verts);
            roundedCube.SetNormals(norms);
            roundedCube.SetUVs(0, uvs);
            roundedCube.SetTriangles(tris, 0);
            // Orientation des triangles : face extérieure vers la normale.
            var t0 = roundedCube.triangles;
            Vector3 p0 = verts[t0[0]], p1 = verts[t0[1]], p2 = verts[t0[2]];
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), norms[t0[0]]) < 0)
            {
                for (int i = 0; i < t0.Length; i += 3) (t0[i + 1], t0[i + 2]) = (t0[i + 2], t0[i + 1]);
                roundedCube.triangles = t0;
            }
            roundedCube.RecalculateBounds();
            return roundedCube;
        }

        static Mesh shard;
        static Mesh ShardMesh()
        {
            if (shard) return shard;
            shard = new Mesh { name = "BoiteMK8_Eclat" };
            var v = new[] { new Vector3(-.5f, -.4f, 0), new Vector3(.5f, -.3f, 0), new Vector3(0, .5f, 0) };
            shard.vertices = new[] { v[0], v[1], v[2], v[0], v[2], v[1] };
            shard.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward };
            shard.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 1), new Vector2(0, 0), new Vector2(.5f, 1), new Vector2(1, 0) };
            shard.triangles = new[] { 0, 2, 1, 3, 5, 4 };
            shard.RecalculateBounds();
            return shard;
        }
    }

    /// <summary>Éclat de verre : vol balistique, rotation, rétrécissement.</summary>
    public class ItemBoxShard : MonoBehaviour
    {
        public Vector3 velocity, spin;
        float age;
        Vector3 startScale;
        void Start() => startScale = transform.localScale;
        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            velocity += Physics.gravity * .6f * dt;
            transform.position += velocity * dt;
            transform.Rotate(spin * dt, Space.Self);
            transform.localScale = startScale * Mathf.Clamp01(1f - age / .9f);
        }
    }
}
