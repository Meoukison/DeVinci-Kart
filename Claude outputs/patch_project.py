# Applique les modifications DeVinci Kart (objets du pack 3MF + boîte façon MK8). Lancé depuis la racine du projet.
import re, sys

def patch(path, pairs):
    s = open(path, encoding='utf-8').read()
    for old, new in pairs:
        n = s.count(old)
        if n != 1: sys.exit(f"{path}: motif trouvé {n} fois : {old[:70]!r}")
        s = s.replace(old, new)
    open(path, 'w', encoding='utf-8', newline='').write(s)
    print("ok", path)

# ---------------------------------------------------------------- KartInventory : Fleur de glace -> Champignon doré
patch("Assets/KartLab/Runtime/KartInventory.cs", [
    ("public enum ItemKind { None=0, Mushroom=1, Star=2, GreenShell=3, Banana=4, IceFlower=5 }",
     "// GoldenMushroom (5) remplace l'ancienne Fleur de glace : même valeur, les boîtes et scènes existantes restent valides.\n"
     "    public enum ItemKind { None=0, Mushroom=1, Star=2, GreenShell=3, Banana=4, GoldenMushroom=5 }"),
    ("roll<Mathf.Lerp(.93f,.8f,back)?ItemKind.Banana:ItemKind.IceFlower;}",
     "roll<Mathf.Lerp(.93f,.8f,back)?ItemKind.Banana:ItemKind.GoldenMushroom;}"),
    ("// Images perso : Resources/ItemIcons/Mushroom.png, Star.png, GreenShell.png, Banana.png, IceFlower.png",
     "// Images perso : Resources/ItemIcons/Mushroom.png, Star.png, GreenShell.png, Banana.png, GoldenMushroom.png"),
    ("Charges=Held==ItemKind.IceFlower?3:1;", "Charges=Held==ItemKind.GoldenMushroom?3:1;"),
    ('ItemKind.IceFlower=>"ICE FLOWER"', 'ItemKind.GoldenMushroom=>"GOLDEN MUSHROOM"'),
    # Use()
    ("            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab || Held==ItemKind.IceFlower&&!icePrefab) return false;\n            switch (Held)\n            {\n                case ItemKind.Mushroom: motor.ApplyBoost(2.2f); break;",
     "            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab) return false;\n            switch (Held)\n            {\n                case ItemKind.Mushroom:\n                case ItemKind.GoldenMushroom: motor.ApplyBoost(2.2f); break;   // champignon doré : 3 turbos (charges)"),
    ("                case ItemKind.GreenShell:\n                case ItemKind.IceFlower:\n                    var bolt = Instantiate(Held==ItemKind.IceFlower?icePrefab:boltPrefab,",
     "                case ItemKind.GreenShell:\n                    var bolt = Instantiate(boltPrefab,"),
    # Throw()
    ("            if (Held == ItemKind.Mushroom || Held == ItemKind.Star) return Use();\n            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab || Held==ItemKind.IceFlower&&!icePrefab) return false;",
     "            if (Held == ItemKind.Mushroom || Held == ItemKind.Star || Held == ItemKind.GoldenMushroom) return Use();\n            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab) return false;"),
    ("                var bolt = Instantiate(Held==ItemKind.IceFlower?icePrefab:boltPrefab, start, Quaternion.LookRotation(direction));",
     "                var bolt = Instantiate(boltPrefab, start, Quaternion.LookRotation(direction));"),
])

# ---------------------------------------------------------------- KartHUD : sons
patch("Assets/KartLab/Runtime/KartHUD.cs", [
    ('if (text == "USED GREEN SHELL" || text == "USED ICE FLOWER") return (Sfx("Lancer"), .6f, text.Contains("ICE") ? 1.25f : 1);',
     'if (text == "USED GREEN SHELL") return (Sfx("Lancer"), .6f, 1);'),
])

# ---------------------------------------------------------------- ItemModels : commentaire
patch("Assets/KartLab/Runtime/ItemModels.cs", [
    ("/// (Mushroom, Star, GreenShell, Banana, IceFlower) remplace", "/// (Mushroom, Star, GreenShell, Banana, GoldenMushroom) remplace"),
])

# ---------------------------------------------------------------- BuildDemo (générateur de la démo KartLab)
patch("Assets/KartLab/Editor/BuildDemo.cs", [
    ("Supply(ItemKind.IceFlower,", "Supply(ItemKind.GoldenMushroom,"),
    ("                case ItemKind.IceFlower:\n                    var flower=Model(\"platformer-kit\",\"flowers-tall\",root.transform,Vector3.zero,1.2f);Tint(flower,cyan);\n                    var gem=Model(\"platformer-kit\",\"jewel\",root.transform,new Vector3(0,.3f,0),1.2f);Tint(gem,cream);break;",
     "                case ItemKind.GoldenMushroom:\n                    var golden=Model(\"food-kit\",\"mushroom\",root.transform,Vector3.zero,6);Tint(golden,amber);break;"),
    ("var art=ItemArt(frozen?ItemKind.IceFlower:ItemKind.GreenShell,go.transform);",
     "var art=frozen?IceArt(go.transform):ItemArt(ItemKind.GreenShell,go.transform);"),
    ("        static void BuildItemPrefabs()",
     "        /// <summary>Visuel du tir de glace (projectile conservé pour la démo).</summary>\n"
     "        static GameObject IceArt(Transform parent)\n        {\n"
     "            var root=new GameObject(\"Ice art\");root.transform.SetParent(parent,false);\n"
     "            var flower=Model(\"platformer-kit\",\"flowers-tall\",root.transform,Vector3.zero,1.2f);Tint(flower,cyan);\n"
     "            var gem=Model(\"platformer-kit\",\"jewel\",root.transform,new Vector3(0,.3f,0),1.2f);Tint(gem,cream);\n"
     "            return root;\n        }\n        static void BuildItemPrefabs()"),
])

# ---------------------------------------------------------------- DemoVerification
patch("Assets/KartLab/Runtime/DemoVerification.cs", [
    ('inventory.Pickup(ItemKind.IceFlower);yield return new WaitForSeconds(.7f);\n            Check("Ice flower begins with three shots",inventory.Charges==3&&inventory.Held==ItemKind.IceFlower);\n            inventory.Use();Check("Ice retains two shots",inventory.Charges==2&&inventory.Held==ItemKind.IceFlower);\n            yield return new WaitForSeconds(.3f);inventory.Use();yield return new WaitForSeconds(.3f);inventory.Use();Check("Third ice shot empties slot",inventory.Held==ItemKind.None);',
     'inventory.Pickup(ItemKind.GoldenMushroom);yield return new WaitForSeconds(.7f);\n            Check("Golden mushroom begins with three boosts",inventory.Charges==3&&inventory.Held==ItemKind.GoldenMushroom);\n            inventory.Use();Check("Golden mushroom retains two boosts",inventory.Charges==2&&inventory.Held==ItemKind.GoldenMushroom);\n            yield return new WaitForSeconds(.3f);inventory.Use();yield return new WaitForSeconds(.3f);inventory.Use();Check("Third boost empties slot",inventory.Held==ItemKind.None);'),
    ("inventory.Pickup(ItemKind.IceFlower);yield return new WaitForSeconds(.7f);\n            Check(\"Held 3D item matches inventory\",cockpit.itemModels[(int)ItemKind.IceFlower].activeSelf",
     "inventory.Pickup(ItemKind.GoldenMushroom);yield return new WaitForSeconds(.7f);\n            Check(\"Held 3D item matches inventory\",cockpit.itemModels[(int)ItemKind.GoldenMushroom].activeSelf"),
])

# ---------------------------------------------------------------- SceneFixes : boîtes façon Mario Kart 8
s = open("Assets/DeVinciKart/Scripts/SceneFixes.cs", encoding='utf-8').read()
start = s.index("        const string GiftResource")
end = s.index("        // ---------------------------------------------------------------- immeubles coupés")
new_block = '''        // ---------------------------------------------------------------- boîtes à objets

        /// <summary>
        /// Remplace le visuel des boîtes à objets par la boîte façon Mario Kart 8 (cube de verre irisé + « ? », voir ItemBoxMK8).
        /// La zone de prise (trigger), la rotation, le flottement et la réapparition restent ceux de TrackZone.
        /// </summary>
        static void ReplaceItemBoxes(Scene scene)
        {
            int count = 0;
            foreach (var zone in Object.FindObjectsByType<KartLab.TrackZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (zone.gameObject.scene != scene || zone.kind != KartLab.ZoneKind.ItemBox || !zone.visual) continue;
                if (zone.visual.Find(ItemBoxMK8.RootName)) continue;
                var box = ItemBoxMK8.Build(zone.visual, BoxSize);
                if (!box) return;   // shaders absents : on garde les boîtes d'origine
                foreach (var r in zone.visual.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(box)) r.enabled = false;
                foreach (var r in zone.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(zone.visual)) r.enabled = false;
                if (!zone.TryGetComponent<ItemBoxMK8>(out var anim)) anim = zone.gameObject.AddComponent<ItemBoxMK8>();
                anim.visual = zone.visual;
                count++;
            }
            if (count > 0) Debug.Log($"[DeVinci Kart] {count} boîtes à objets remplacées par la boîte façon Mario Kart 8.");
        }

        const float BoxSize = 1.25f;   // côté du cube, en mètres (centré à hauteur de cockpit comme le visuel d'origine)

'''
s = s[:start] + new_block + s[end:]
open("Assets/DeVinciKart/Scripts/SceneFixes.cs", 'w', encoding='utf-8', newline='').write(s)
print("ok SceneFixes")
