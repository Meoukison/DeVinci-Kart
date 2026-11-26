using System.Collections.Generic;
using UnityEngine;

namespace KartLab
{
    /// <summary>
    /// Modèles 3D d'objets personnalisés : un modèle placé dans Resources/ItemModels/ et nommé comme l'objet
    /// (Mushroom, Star, GreenShell, Banana, GoldenMushroom) remplace automatiquement le visuel d'origine :
    /// sur le tableau de bord, dans la main VR, et pour la carapace lancée / la banane posée / le tir de glace.
    /// </summary>
    public static class ItemModels
    {
        static readonly Dictionary<ItemKind, GameObject> cache = new();

        public static GameObject Prefab(ItemKind kind)
        {
            if (kind == ItemKind.None) return null;
            if (!cache.TryGetValue(kind, out var go)) { go = Resources.Load<GameObject>("ItemModels/" + kind); cache[kind] = go; }
            return go;
        }

        /// <summary>Crée une copie purement visuelle du modèle, à la taille voulue (plus grande dimension, en mètres), centrée sur parent.</summary>
        public static GameObject Spawn(ItemKind kind, Transform parent, float size, bool onGround = false)
        {
            var prefab = Prefab(kind);
            if (!prefab) return null;
            var root = new GameObject("Modele_" + kind);
            root.transform.SetParent(parent, false);
            var model = Object.Instantiate(prefab, root.transform, false);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var b in model.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(b);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // mise à l'échelle et centrage d'après les bornes réelles du modèle
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
                float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (biggest > 1e-5f)
                {
                    float k = size / biggest;
                    model.transform.localScale = Vector3.one * k;   // bornes mesurées en monde : rapport direct
                    model.transform.position += (root.transform.position - b.center) * k;
                    if (onGround)
                    {   // posé : le bas du modèle sur le point d'ancrage (sinon les pans de la banane passent sous la route)
                        var g = renderers[0].bounds; foreach (var r in renderers) g.Encapsulate(r.bounds);
                        model.transform.position += Vector3.up * (root.transform.position.y - g.min.y);
                    }
                }
            }
            return root;
        }

        /// <summary>Cache le visuel d'origine d'un objet instancié (carapace, banane…) et y met le modèle personnalisé.</summary>
        public static void Reskin(GameObject spawned, ItemKind kind)
        {
            if (!spawned || !Prefab(kind)) return;
            var renderers = spawned.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            foreach (var r in renderers) r.enabled = false;
            var anchor = new GameObject("Ancre_Modele").transform;
            anchor.SetParent(spawned.transform, false);
            var proj = spawned.GetComponent<KartProjectile>();
            bool onGround = !proj;   // banane posée : bas du modèle sur le bas du visuel d'origine (au ras du sol)
            anchor.position = onGround ? new Vector3(b.center.x, b.min.y, b.center.z) : b.center;
            Spawn(kind, proj && proj.spinningArt ? proj.spinningArt : anchor, Mathf.Max(.3f, Mathf.Max(b.size.x, b.size.y, b.size.z)), onGround);
        }
    }
}
