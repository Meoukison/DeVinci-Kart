using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// Correctifs appliqués au chargement d'un circuit, sans régénérer la scène.
    /// - Murs de bordure du quartier de l'Ange : faces simples posées en miroir, donc invisibles depuis la piste
    ///   alors que leur collision bloque (« murs invisibles »). On leur ajoute la face arrière.
    /// - Immeubles du quartier de l'Ange coupés en bordure du modèle : on retire seulement les éléments qui flottent
    ///   (fenêtres sans mur derrière), affichage et collision. Les immeubles complets restent.
    /// </summary>
    public static class SceneFixes
    {
        const string QuarterPrefix = "Quartier_CitySlicker";
        const string BuildingMaterial = "t_city_buidings1";
        static readonly string[] DoubleSidedObjects = { "Murs_Bordure_Quartier" };
        static readonly string[] HiddenObjects = { "Credits_CC-BY" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply(SceneManager.GetActiveScene());
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

        static void Apply(Scene scene)
        {
            if (!scene.IsValid()) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (System.Array.IndexOf(DoubleSidedObjects, t.name) >= 0) AddBackFaces(t.gameObject);
                    if (t.name.StartsWith(QuarterPrefix)) RemoveBuildings(t);
                    // Crédit CC-BY affiché en 3D dans le décor : déplacé dans CREDITS.md.
                    if (System.Array.IndexOf(HiddenObjects, t.name) >= 0) t.gameObject.SetActive(false);
                }
            }
        }

        // ---------------------------------------------------------------- immeubles coupés

        const float MaxPieceSize = 4f;     // au-delà (diagonale en m), c est un mur : on garde
        const float SupportDistance = 1f;

        /// <summary>
        /// Retire uniquement les éléments d'immeubles qui flottent (fenêtres, encadrements… sans mur derrière),
        /// restes de la découpe du quartier. Les immeubles complets ne sont pas touchés.
        /// </summary>
        static void RemoveBuildings(Transform quarter)
        {
            Physics.SyncTransforms();
            // Le quartier est en miroir : ses murs sont vus « de dos » depuis l'extérieur. Les rayons doivent les toucher quand même.
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            int removedPieces = 0, meshes = 0;
            foreach (var r in quarter.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled) continue;
                bool building = false;
                foreach (var m in r.sharedMaterials) if (m && m.name.StartsWith(BuildingMaterial)) { building = true; break; }
                if (!building) continue;
                var collider = r.GetComponent<MeshCollider>();
                var mesh = collider ? collider.sharedMesh : null;   // le MeshFilter peut pointer vers le maillage combiné (static batching)
                if (!mesh || !collider.enabled) continue;
                int removed = FilterFloatingPieces(r, collider, mesh);
                if (removed > 0) { removedPieces += removed; meshes++; }
            }
            Physics.queriesHitBackfaces = backfaces;
            if (removedPieces > 0) Debug.Log($"[DeVinci Kart] {removedPieces} éléments d'immeubles flottants (sans mur) retirés dans {meshes} maillages du quartier de l'Ange.");
        }

        static int FilterFloatingPieces(MeshRenderer renderer, MeshCollider collider, Mesh mesh)
        {
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            int triCount = tris.Length / 3;
            var tr = renderer.transform;

            // Éléments connexes : sommets soudés par position (le glTF duplique les sommets par UV).
            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int x, int y) { x = Find(x); y = Find(y); if (x != y) parent[x] = y; }
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 200f);   // 5 mm
                if (weld.TryGetValue(key, out int other)) Union(i, other); else weld[key] = i;
            }
            for (int t = 0; t < triCount; t++) { Union(tris[t * 3], tris[t * 3 + 1]); Union(tris[t * 3], tris[t * 3 + 2]); }

            var pieceOfTri = new int[triCount];
            var pieces = new Dictionary<int, (Bounds bounds, Vector3 normal, Vector3 center, float area, List<int> triangles)>();
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = tr.TransformPoint(verts[tris[t * 3]]), b = tr.TransformPoint(verts[tris[t * 3 + 1]]), c = tr.TransformPoint(verts[tris[t * 3 + 2]]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * .5f;
                int root = Find(tris[t * 3]);
                pieceOfTri[t] = root;
                if (!pieces.TryGetValue(root, out var p)) p = (new Bounds(a, Vector3.zero), Vector3.zero, Vector3.zero, 0f, new List<int>());
                p.bounds.Encapsulate(a); p.bounds.Encapsulate(b); p.bounds.Encapsulate(c);
                p.normal += cross; p.center += (a + b + c) / 3f * area; p.area += area; p.triangles.Add(t);
                pieces[root] = p;
            }

            var floating = new HashSet<int>();
            foreach (var kv in pieces)
            {
                var p = kv.Value;
                if (p.area <= 0 || p.bounds.size.magnitude > MaxPieceSize) continue;   // grand élément = mur, on garde
                Vector3 n = p.normal.sqrMagnitude > 1e-8f ? p.normal.normalized : Vector3.forward;
                Vector3 center = p.center / p.area;
                if (!Supported(center, n, collider, kv.Key, pieceOfTri) && !Supported(center, -n, collider, kv.Key, pieceOfTri))
                    floating.Add(kv.Key);
            }
            if (floating.Count == 0) return 0;

            // Nouveau maillage sans les éléments flottants (mêmes sommets, sous-maillages filtrés).
            var filtered = Object.Instantiate(mesh);
            filtered.name = mesh.name + "_sansFlottants";
            int offset = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var sub = mesh.GetTriangles(s);
                var kept = new List<int>(sub.Length);
                for (int i = 0; i + 2 < sub.Length; i += 3)
                {
                    int t = offset + i / 3;
                    if (t < triCount && floating.Contains(pieceOfTri[t])) continue;
                    kept.Add(sub[i]); kept.Add(sub[i + 1]); kept.Add(sub[i + 2]);
                }
                filtered.SetTriangles(kept, s, false);
                offset += sub.Length / 3;
            }
            filtered.RecalculateBounds();

            var child = new GameObject(renderer.name + " (sans éléments flottants)");
            child.transform.SetParent(tr, false);
            child.AddComponent<MeshFilter>().sharedMesh = filtered;
            var r = child.AddComponent<MeshRenderer>();
            r.sharedMaterials = renderer.sharedMaterials;
            r.shadowCastingMode = renderer.shadowCastingMode;
            renderer.enabled = false;
            collider.sharedMesh = filtered;
            return floating.Count;
        }

        /// <summary>Y a-t-il une surface (mur) derrière l'élément, dans cette direction ?</summary>
        static bool Supported(Vector3 center, Vector3 dir, MeshCollider self, int piece, int[] pieceOfTri)
        {
            Vector3 origin = center - dir * .3f;   // on part un peu devant pour ne pas rater un mur collé à la fenêtre
            foreach (var hit in Physics.RaycastAll(origin, dir, SupportDistance + .3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == self && hit.triangleIndex >= 0 && hit.triangleIndex < pieceOfTri.Length && pieceOfTri[hit.triangleIndex] == piece) continue;
                if (hit.collider.GetComponentInParent<KartLab.KartMotor>()) continue;
                return true;
            }
            return false;
        }

        static void AddBackFaces(GameObject go)
        {
            if (go.transform.Find("Face arrière")) return;
            var renderer = go.GetComponent<MeshRenderer>();
            // Après le static batching, le MeshFilter pointe vers le maillage combiné : on repart du maillage du collider.
            var collider = go.GetComponent<MeshCollider>();
            var source = collider ? collider.sharedMesh : null;
            if (!renderer || !source || !source.isReadable) return;

            var back = new Mesh { name = source.name + "_verso", indexFormat = source.indexFormat };
            back.vertices = source.vertices;
            var normals = source.normals;
            for (int i = 0; i < normals.Length; i++) normals[i] = -normals[i];
            back.normals = normals;
            back.uv = source.uv;
            var tris = source.triangles;
            for (int i = 0; i + 2 < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            back.triangles = tris;
            back.RecalculateBounds();

            var child = new GameObject("Face arrière");
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = back;
            var r = child.AddComponent<MeshRenderer>();
            r.sharedMaterials = renderer.sharedMaterials;
            r.shadowCastingMode = renderer.shadowCastingMode;
        }
    }
}
