using System.Collections.Generic;
using UnityEngine;

namespace KartLab
{
    // Explicit values preserve existing serialized slot/box values.
    // GoldenMushroom (5) remplace l'ancienne Fleur de glace : même valeur, les boîtes et scènes existantes restent valides.
    public enum ItemKind { None=0, Mushroom=1, Star=2, GreenShell=3, Banana=4, GoldenMushroom=5 }
    public class KartInventory : MonoBehaviour
    {
        public GameObject boltPrefab, trapPrefab, icePrefab;
        public Texture2D[] icons;
        public ItemKind Held { get; private set; }
        public bool Rolling { get; private set; }
        public float useCooldown = .25f;
        [Tooltip("Durée de la roulette d'objets (s).")]
        public float rollDuration = .65f;
        public float RollStartTime { get; private set; }
        /// <summary>Objet sur lequel la roulette va s'arrêter.</summary>
        public ItemKind Pending => pending;
        public int racePosition=1, racerCount=1;
        public bool useRankWeights;
        public void SetRacePosition(int position,int total){racerCount=Mathf.Max(1,total);racePosition=Mathf.Clamp(position,1,racerCount);useRankWeights=racerCount>1;}
        ItemKind RollItem(){if(!useRankWeights||racerCount<2)return (ItemKind)Random.Range(1,6);float back=(racePosition-1f)/(racerCount-1);float roll=Random.value;return roll<Mathf.Lerp(.1f,.35f,back)?ItemKind.Mushroom:roll<Mathf.Lerp(.15f,.55f,back)?ItemKind.Star:roll<.73f?ItemKind.GreenShell:roll<Mathf.Lerp(.93f,.8f,back)?ItemKind.Banana:ItemKind.GoldenMushroom;}
        public int Charges { get; private set; }
        float nextUse;
        ItemKind pending;
        readonly Queue<GameObject> traps = new();
        KartMotor motor;
        void Awake()
        {
            motor = GetComponent<KartMotor>();
            // Images perso : Resources/ItemIcons/Mushroom.png, Star.png, GreenShell.png, Banana.png, GoldenMushroom.png
            for (int k = 1; k <= 5; k++)
            {
                var t = Resources.Load<Texture2D>("ItemIcons/" + (ItemKind)k);
                if (!t) continue;
                if (icons == null || icons.Length < 6) { var a = new Texture2D[6]; if (icons != null) System.Array.Copy(icons, a, icons.Length); icons = a; }
                icons[k] = t;
            }
        }
        public bool Pickup(ItemKind kind = ItemKind.None)
        {
            if (Held != ItemKind.None || Rolling) return false;
            pending = kind == ItemKind.None ? RollItem() : kind;
            Rolling = true; RollStartTime = Time.time; Invoke(nameof(FinishRoll), rollDuration); motor?.Notify("ITEM COLLECTED"); return true;
        }
        void FinishRoll() { Held = pending; Charges=Held==ItemKind.GoldenMushroom?3:1; Rolling = false; motor?.Notify(Name(Held) + " READY"); }
        public static string Name(ItemKind kind) => kind switch
        { ItemKind.Mushroom=>"DASH MUSHROOM",ItemKind.Star=>"SUPER STAR",ItemKind.GreenShell=>"GREEN SHELL",ItemKind.Banana=>"BANANA",ItemKind.GoldenMushroom=>"GOLDEN MUSHROOM",_=>"EMPTY" };
        public Texture2D Icon(ItemKind kind) => icons!=null && (int)kind<icons.Length ? icons[(int)kind] : null;
        public bool Use(bool backward=false, bool forward=false)
        {
            if (Held == ItemKind.None || Rolling || Time.time < nextUse || !motor || motor.Resetting) return false;
            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab) return false;
            switch (Held)
            {
                case ItemKind.Mushroom:
                case ItemKind.GoldenMushroom: motor.ApplyBoost(2.2f); break;   // champignon doré : 3 turbos (charges)
                case ItemKind.Star: motor.ApplyStar(5); break;
                case ItemKind.GreenShell:
                    var bolt = Instantiate(boltPrefab, transform.position + transform.forward * (backward?-1.5f:1.5f) + Vector3.up * .45f, transform.rotation*Quaternion.Euler(0,backward?180:0,0));
                    ItemModels.Reskin(bolt, Held);
                    bolt.GetComponent<KartProjectile>().Launch(motor); break;
                case ItemKind.Banana:
                    GameObject trap;
                    if (forward && !backward)
                    {
                        // Banane lancée en cloche DEVANT le kart (comme dans Mario Kart en poussant le stick vers le haut).
                        trap = Instantiate(trapPrefab, transform.position + transform.forward * 1.2f + Vector3.up * 1.1f, transform.rotation);
                        ItemModels.Reskin(trap, ItemKind.Banana);
                        float ahead = 13f + Mathf.Max(0, motor.Speed) * .55f;
                        ThrownBanana.Launch(trap, transform.position + transform.forward * ahead, .65f);
                    }
                    else
                    {
                        trap = Instantiate(trapPrefab, transform.position - transform.forward * 1.8f + Vector3.up * .04f, transform.rotation);
                        ItemModels.Reskin(trap, ItemKind.Banana);
                    }
                    traps.Enqueue(trap);
                    while (traps.Count > 2) { var old = traps.Dequeue(); if (old) Destroy(old); }
                    break;
            }
            Consume(); return true;
        }
        void Consume()
        {
            motor.Notify("USED " + Name(Held));
            Charges--; if(Charges<=0)Held = ItemKind.None;
            nextUse = Time.time + useCooldown;
        }
        /// <summary>
        /// Lancer à la main (VR) : la carapace / la fleur partent dans la direction du geste,
        /// la banane tombe là où on la jette. (Champignon et étoile : en VR ils s'activent à la gâchette, voir KartVRHands.)
        /// </summary>
        public bool Throw(Vector3 origin, Vector3 velocity)
        {
            if (Held == ItemKind.None || Rolling || Time.time < nextUse || !motor || motor.Resetting) return false;
            if (Held == ItemKind.Mushroom || Held == ItemKind.Star || Held == ItemKind.GoldenMushroom) return Use();
            if (Held == ItemKind.GreenShell && !boltPrefab || Held == ItemKind.Banana && !trapPrefab) return false;
            Vector3 kartVelocity = motor.Body ? motor.Body.linearVelocity : Vector3.zero;
            Vector3 relative = velocity - kartVelocity;
            Vector3 flat = Vector3.ProjectOnPlane(relative, Vector3.up);
            bool tossed = flat.magnitude > .8f;
            Vector3 direction = tossed ? flat.normalized : transform.forward;
            if (Held == ItemKind.Banana)
            {
                // Un simple lâcher la pose derrière le kart, comme avant.
                Vector3 landing = tossed ? origin + flat * .35f : transform.position - transform.forward * 1.8f;
                Vector3 ground = landing;
                float best = float.MaxValue;
                foreach (var hit in Physics.RaycastAll(landing + Vector3.up * 3, Vector3.down, 12, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.distance < best && !hit.collider.GetComponentInParent<KartMotor>()) { best = hit.distance; ground = hit.point; }
                if (best == float.MaxValue) ground.y = transform.position.y;
                var trap = Instantiate(trapPrefab, ground + Vector3.up * .04f, Quaternion.LookRotation(direction));
                ItemModels.Reskin(trap, ItemKind.Banana);
                traps.Enqueue(trap);
                while (traps.Count > 2) { var old = traps.Dequeue(); if (old) Destroy(old); }
            }
            else
            {
                Vector3 start = new Vector3(origin.x, transform.position.y + .45f, origin.z) + direction * .6f;
                var bolt = Instantiate(boltPrefab, start, Quaternion.LookRotation(direction));
                ItemModels.Reskin(bolt, Held);
                bolt.GetComponent<KartProjectile>().Launch(motor);
            }
            Consume(); return true;
        }
    }
}
