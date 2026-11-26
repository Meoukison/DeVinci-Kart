# VR : tête fixe et proche du volant, roulette d'objets en 3D, prise de l'objet à la main droite.
import sys

def patch(path, pairs):
    s = open(path, encoding='utf-8').read()
    for old, new in pairs:
        n = s.count(old)
        if n != 1: sys.exit(f"{path}: motif trouvé {n} fois : {old[:80]!r}")
        s = s.replace(old, new)
    open(path, 'w', encoding='utf-8', newline='').write(s)
    print("ok", path)

R = "Assets/KartLab/Runtime/"

patch(R + "KartView.cs", [
    ("""        [Tooltip("En VR, avance (m) la tête vers le volant pour qu'il soit à portée de bras.")]
        public float vrSeatForward = .16f;""",
     """        [Tooltip("En VR, avance (m) la tête vers le volant pour qu'il soit à portée de bras.")]
        public float vrSeatForward = .30f;
        [Tooltip("En VR, la tête reste fixe dans le siège : seule la rotation du casque est suivie (se pencher ne déplace pas la vue).")]
        public bool vrLockHeadPosition = true;"""),
    # ligne cassée : la fin était passée dans le commentaire (portée du volant et vignette jamais relues)
    ("seatHeight=0;wheelDistance=0;   // siège verrouillémotor.input.wheelRange=",
     "seatHeight=0;wheelDistance=0;   // siège verrouillé\n                motor.input.wheelRange="),
    ("                    view.transform.SetLocalPositionAndRotation(p, q);",
     "                    // Tête fixe : la position reste celle du calibrage (place du pilote), seule l'orientation suit le casque.\n"
     "                    view.transform.SetLocalPositionAndRotation(vrLockHeadPosition ? headOrigin : p, q);"),
])

patch(R + "KartVRHands.cs", [
    ("public Vector3 vrItemHolderPosition = new Vector3(.36f, .62f, .44f);",
     "public Vector3 vrItemHolderPosition = new Vector3(.32f, .70f, .22f);"),
    ("""            // 1. L'objet du tableau de bord (carapace, banane, champignon...).
            if (inventory && !inventory.Rolling && inventory.Held != ItemKind.None && other.mode != Mode.Item
                && cockpit && cockpit.heldMount && Vector3.Distance(hand.position, cockpit.heldMount.position) < (hand.side > 0 ? rightHandItemRadius : itemGrabRadius))
            {""",
     """            // 1. L'objet du tableau de bord (carapace, banane, champignon...).
            //    Main droite : comme pour le volant, il suffit d'appuyer sur la prise (grip) avec la main hors du volant,
            //    l'objet vient dans la main ; près du support, ça marche aussi. Main gauche : seulement près du support.
            bool itemReady = inventory && !inventory.Rolling && inventory.Held != ItemKind.None && other.mode != Mode.Item;
            bool nearHolder = cockpit && cockpit.heldMount && Vector3.Distance(hand.position, cockpit.heldMount.position) < (hand.side > 0 ? rightHandItemRadius : itemGrabRadius);
            bool rightHandFree = hand.side > 0 && !(wheel && NearWheel(hand.position, out _));
            if (itemReady && (nearHolder || rightHandFree))
            {"""),
])

patch(R + "KartCockpit.cs", [
    ("        float steeringAngle, roll;",
     "        float steeringAngle, roll;\n        Vector3[] itemBaseScales;\n        bool wasRolling; float landedAt = -9f;"),
    ("            for(int n=1;n<itemModels.Length;n++)if(itemModels[n])itemModels[n].SetActive(!inv.Rolling&&!itemInHand&&(int)inv.Held==n);",
     "            UpdateItemDisplay(inv);"),
    ("        void UpdateColumn(Transform shaft)",
     """        /// <summary>
        /// Objet sur le support (visible aussi en VR, où la case d'objet à l'écran n'existe pas) :
        /// pendant la roulette les objets défilent de plus en plus lentement, puis l'objet obtenu apparaît avec un petit « pop ».
        /// </summary>
        void UpdateItemDisplay(KartInventory inv)
        {
            if (itemModels == null) return;
            if (itemBaseScales == null || itemBaseScales.Length != itemModels.Length)
            {
                itemBaseScales = new Vector3[itemModels.Length];
                for (int n = 0; n < itemModels.Length; n++) if (itemModels[n]) itemBaseScales[n] = itemModels[n].transform.localScale;
            }
            if (wasRolling && !inv.Rolling) landedAt = Time.time;
            wasRolling = inv.Rolling;
            int shown = (int)inv.Held;
            float scale = 1f;
            if (inv.Rolling)
            {
                // même défilement que la roulette à l'écran (KartHUD) : rapide au début, ralentit, finit sur l'objet tiré
                float dur = Mathf.Max(.05f, inv.rollDuration);
                float u = Mathf.Clamp01((Time.time - inv.RollStartTime) / dur);
                int total = Mathf.Max(6, Mathf.RoundToInt(dur * 9f));
                float p = total * (1f - Mathf.Pow(1f - u, 3f));
                int pend = Mathf.Clamp((int)inv.Pending, 1, 5);
                int i = Mathf.RoundToInt(p);
                shown = 1 + (((pend - 1 - total + i) % 5) + 5) % 5;
                scale = .8f + .2f * Mathf.Abs(Mathf.Cos((p - i) * Mathf.PI));   // chaque objet « clignote » en passant
            }
            else
            {
                float k = Mathf.Clamp01((Time.time - landedAt) / .28f);
                scale = 1f + .35f * Mathf.Sin(k * Mathf.PI) * (1f - k * .5f);
            }
            for (int n = 1; n < itemModels.Length; n++)
            {
                if (!itemModels[n]) continue;
                bool on = !itemInHand && shown == n;
                itemModels[n].SetActive(on);
                if (on) itemModels[n].transform.localScale = itemBaseScales[n] * scale;
            }
        }
        void UpdateColumn(Transform shaft)"""),
])
