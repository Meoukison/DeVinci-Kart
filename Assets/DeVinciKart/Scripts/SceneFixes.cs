using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// Correctifs appliqués au chargement d'un circuit, sans régénérer la scène.
    /// - Murs de bordure du quartier de l'Ange : faces simples posées en miroir, donc invisibles depuis la piste
    ///   alors que leur collision bloque (« murs invisibles »). On leur ajoute la face arrière.
    /// - Immeubles du quartier de l'Ange : découpés en bordure du modèle (murs manquants, fenêtres qui flottent,
    ///   clignotements). On les retire : affichage et collision des maillages de la matière « t_city_buidings1 ».
    /// </summary>
    public static class SceneFixes
    {
        const string QuarterPrefix = "Quartier_CitySlicker";
        const string BuildingMaterial = "t_city_buidings1";
        static readonly string[] DoubleSidedObjects = { "Murs_Bordure_Quartier" };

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
                }
            }
        }

        static void RemoveBuildings(Transform quarter)
        {
            int removed = 0;
            foreach (var r in quarter.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool building = false;
                foreach (var m in r.sharedMaterials) if (m && m.name.StartsWith(BuildingMaterial)) { building = true; break; }
                if (!building || !r.enabled) continue;
                r.enabled = false;
                foreach (var c in r.GetComponents<Collider>()) c.enabled = false;
                removed++;
            }
            if (removed > 0) Debug.Log($"[DeVinci Kart] {removed} morceaux d'immeubles coupés retirés du quartier de l'Ange.");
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
