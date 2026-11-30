using System.Collections.Generic;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Menu VR : autour du grand panneau du menu, des modèles 3D qui tournent sur des socles
    /// (ancien campus, nouveau campus, volant DeVinci, les trois coupes, karts avec les pilotes).
    /// Ils sont sur les côtés : on les voit en tournant la tête. Modèles allégés dans Resources/MenuModels.
    /// </summary>
    public class MenuShowcase : MonoBehaviour
    {
        Transform root;
        readonly List<(Transform slot, int index)> pilotSlots = new List<(Transform, int)>();
        float nextPilot;

        public void Build(Vector3 eyePos, Vector3 forward, float floorY)
        {
            root = new GameObject("Vitrine_Menu_VR").transform;
            root.SetPositionAndRotation(new Vector3(eyePos.x, floorY, eyePos.z), Quaternion.LookRotation(forward, Vector3.up));
            float top = (eyePos.y - floorY) - .55f;        // dessus des socles, un peu sous les yeux

            Slot(-70f, 2.7f, top, "ANCIEN CAMPUS", Load("MenuModels/AncienCampus"), 1.5f, 14f);
            Slot(70f, 2.7f, top, "NOUVEAU CAMPUS", Load("MenuModels/NouveauCampus"), 1.5f, -14f);
            Slot(-106f, 2.5f, top, "LE VOLANT", Load("MenuModels/Volant"), .65f, 35f, true);
            CupsSlot(106f, 2.5f, top);
            PilotSlot(-140f, 2.8f, top, 0);
            PilotSlot(140f, 2.8f, top, 4);
        }

        GameObject Load(string path)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (!prefab) { Debug.LogWarning("[Menu VR] Modèle introuvable : Resources/" + path); return null; }
            var go = Instantiate(prefab);
            FixMaterials(go);
            return go;
        }

        /// <summary>Matériau URP Lit opaque avec la texture du modèle (certains matériaux glTF n'apparaissent pas en jeu).</summary>
        static void FixMaterials(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var mats = new Material[Mathf.Max(1, src.Length)];
                for (int i = 0; i < mats.Length; i++)
                {
                    var o = i < src.Length ? src[i] : null;
                    Texture tex = null; Color col = Color.white;
                    if (o)
                    {
                        foreach (var prop in new[] { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" })
                            if (o.HasProperty(prop) && o.GetTexture(prop)) { tex = o.GetTexture(prop); break; }
                        foreach (var prop in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (o.HasProperty(prop)) { col = o.GetColor(prop); break; }
                    }
                    var m = DKFx.LitMat(new Color(col.r, col.g, col.b, 1f), .1f, .45f);
                    if (tex) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        Transform Pedestal(float angle, float dist, float top, string label)
        {
            var slot = new GameObject("Socle_" + label).transform;
            slot.SetParent(root, false);
            slot.localPosition = Quaternion.Euler(0, angle, 0) * Vector3.forward * dist;
            slot.localRotation = Quaternion.LookRotation(-new Vector3(slot.localPosition.x, 0, slot.localPosition.z).normalized, Vector3.up);
            var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ped.GetComponent<Collider>());
            ped.transform.SetParent(slot, false);
            ped.transform.localPosition = new Vector3(0, top * .5f, 0);
            ped.transform.localScale = new Vector3(1.1f, top * .5f, 1.1f);
            ped.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(.2f, .08f, .32f), .2f, .5f);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(slot, false);
            ring.transform.localPosition = new Vector3(0, top + .01f, 0);
            ring.transform.localScale = new Vector3(1.16f, .015f, 1.16f);
            ring.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(.9f, 0f, .49f), .3f, .6f);
            var l = new GameObject("Lumiere").AddComponent<Light>();
            l.transform.SetParent(slot, false);
            l.transform.localPosition = new Vector3(0, top + 1.6f, .8f);
            l.type = LightType.Point; l.range = 3.5f; l.intensity = 2.2f; l.color = new Color(1f, .93f, .85f);
            if (!string.IsNullOrEmpty(label))
            {
                var t = DKFx.BigText(slot, label, .16f, Color.white);
                t.localPosition = new Vector3(0, top + 1.35f, 0);
                t.localRotation = Quaternion.Euler(0, 180f, 0);
            }
            return slot;
        }

        /// <summary>Plateau tournant sur un socle, le modèle posé dessus à la bonne taille.</summary>
        void Slot(float angle, float dist, float top, string label, GameObject model, float size, float spin, bool upright = false)
        {
            var slot = Pedestal(angle, dist, top, label);
            if (!model) return;
            var turn = new GameObject("Plateau").transform;
            turn.SetParent(slot, false);
            turn.localPosition = new Vector3(0, top + .02f, 0);
            turn.gameObject.AddComponent<Spin>().speed = spin;
            model.transform.SetParent(turn, false);
            model.transform.localPosition = Vector3.zero;
            if (upright) model.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            Fit(model, turn, size);
        }

        void CupsSlot(float angle, float dist, float top)
        {
            var slot = Pedestal(angle, dist, top, "LES COUPES");
            var turn = new GameObject("Plateau").transform;
            turn.SetParent(slot, false);
            turn.localPosition = new Vector3(0, top + .02f, 0);
            turn.gameObject.AddComponent<Spin>().speed = 25f;
            float[] xs = { 0f, -.36f, .36f };
            float[] hs = { .55f, .42f, .36f };
            for (int i = 0; i < 3; i++)
            {
                var cup = Load("Trophees/Coupe_" + (i + 1));
                if (!cup) continue;
                var holder = new GameObject("Coupe_" + (i + 1)).transform;
                holder.SetParent(turn, false);
                holder.localPosition = new Vector3(xs[i], 0, i == 0 ? .08f : -.05f);
                cup.transform.SetParent(holder, false);
                cup.transform.localPosition = Vector3.zero;
                Fit(cup, holder, hs[i], true);
            }
        }

        void PilotSlot(float angle, float dist, float top, int startIndex)
        {
            var slot = Pedestal(angle, dist, top, RivalRoster.All[startIndex % RivalRoster.All.Length].display.ToUpperInvariant());
            var turn = new GameObject("Plateau").transform;
            turn.SetParent(slot, false);
            turn.localPosition = new Vector3(0, top + .02f, 0);
            turn.gameObject.AddComponent<Spin>().speed = 30f;
            pilotSlots.Add((turn, startIndex - 1));
            ShowPilot(pilotSlots.Count - 1);
            nextPilot = Time.time + 4f;
        }

        void ShowPilot(int slotIndex)
        {
            var (turn, idx) = pilotSlots[slotIndex];
            idx = (idx + 1) % RivalRoster.All.Length;
            pilotSlots[slotIndex] = (turn, idx);
            for (int i = turn.childCount - 1; i >= 0; i--) Destroy(turn.GetChild(i).gameObject);
            var p = RivalRoster.All[idx];
            var kartPrefab = Resources.Load<GameObject>("Menu/KartMenu");
            if (!kartPrefab) return;
            var kart = Instantiate(kartPrefab, turn, false);
            foreach (var c in kart.GetComponentsInChildren<Collider>()) Destroy(c);
            var paint = DKFx.LitMat(p.paint, .35f, .65f);
            var dark = DKFx.LitMat(new Color(.05f, .055f, .065f), 0f, .2f);
            var metal = DKFx.LitMat(new Color(.42f, .48f, .53f), .75f, .45f);
            foreach (var r in kart.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] ? mats[i].name : "";
                    mats[i] = n.Contains("Blue") ? paint : (n.Contains("80") || n.Contains("60")) ? metal : dark;
                }
                r.sharedMaterials = mats;
            }
            var model = RivalRoster.Model(p.id);
            if (model)
            {
                var d = Instantiate(model, kart.transform, false);   // le pilote est modélisé dans le repère du kart
                d.transform.localPosition = Vector3.zero; d.transform.localRotation = Quaternion.identity; d.transform.localScale = Vector3.one;
                foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            Fit(kart, turn, 1.0f, false, true);
            // nom sur l'étiquette du socle
            var slot = turn.parent;
            foreach (var tm in slot.GetComponentsInChildren<TextMesh>())
                if (tm.transform.parent && tm.transform.parent.parent == slot) tm.text = p.display.ToUpperInvariant();
            PopIn.Add(kart.transform, 0f, false);
        }

        /// <summary>Met le modèle à la taille voulue (plus grande dimension, ou hauteur), centré, posé sur le plateau.</summary>
        static void Fit(GameObject go, Transform onto, float size, bool byHeight = false, bool byLength = false)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float dim = byHeight ? b.size.y : byLength ? Mathf.Max(b.size.x, b.size.z) : Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (dim > 1e-4f) go.transform.localScale *= size / dim;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += new Vector3(onto.position.x - b.center.x, onto.position.y - b.min.y, onto.position.z - b.center.z);
        }

        void Update()
        {
            if (pilotSlots.Count == 0 || Time.time < nextPilot) return;
            nextPilot = Time.time + 4f;
            for (int i = 0; i < pilotSlots.Count; i++) ShowPilot(i);
        }

        void OnDestroy() { if (root) Destroy(root.gameObject); }
    }
}
