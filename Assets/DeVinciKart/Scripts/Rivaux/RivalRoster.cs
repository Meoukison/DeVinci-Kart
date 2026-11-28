using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Les 9 pilotes adverses. Modèles assis dans Assets/Resources/Pilotes/&lt;id&gt;.glb
    /// (déjà placés dans le repère du kart Keith : il suffit de les poser sous « Complete racing kart »).
    /// </summary>
    public static class RivalRoster
    {
        public struct Pilot
        {
            public string id, display;
            public Color paint;
            /// <summary>0 = sage, 1 = va au contact dès qu'il le peut.</summary>
            public float aggression;
            /// <summary>Écart visé par défaut avec le joueur (m, positif = devant).</summary>
            public float baseGap;
        }

        // Écarts répartis devant / derrière : la moitié reste autour du joueur pour les duels.
        public static readonly Pilot[] All =
        {
            new Pilot { id = "Mario",     display = "Mario",        paint = new Color(.85f, .08f, .08f), aggression = .55f, baseGap =  48f },
            new Pilot { id = "Luigi",     display = "Luigi",        paint = new Color(.10f, .62f, .18f), aggression = .40f, baseGap =  30f },
            new Pilot { id = "Peach",     display = "Peach",        paint = new Color(.98f, .48f, .70f), aggression = .35f, baseGap =  17f },
            new Pilot { id = "Daisy",     display = "Daisy",        paint = new Color(1f,   .55f, .08f), aggression = .60f, baseGap =   8f },
            new Pilot { id = "Rosalina",  display = "Harmonie",     paint = new Color(.20f, .75f, .78f), aggression = .30f, baseGap =   2f },
            new Pilot { id = "BabyPeach", display = "Bébé Peach",   paint = new Color(1f,   .70f, .82f), aggression = .70f, baseGap =  -4f },
            new Pilot { id = "Yoshi",     display = "Yoshi",        paint = new Color(.95f, .82f, .12f), aggression = .50f, baseGap = -11f },
            new Pilot { id = "Wario",     display = "Wario",        paint = new Color(.95f, .85f, .05f), aggression = .95f, baseGap = -20f },
            new Pilot { id = "Waluigi",   display = "Waluigi",      paint = new Color(.42f, .12f, .62f), aggression = .85f, baseGap = -34f },
        };

        public static GameObject Model(string id) => Resources.Load<GameObject>("Pilotes/" + id);
    }
}
