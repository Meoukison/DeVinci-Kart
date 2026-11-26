using UnityEngine;
using UnityEngine.UI;

namespace KartLab
{
    public class KartHUD : MonoBehaviour
    {
        public KartMotor motor;
        public KartView kartView;
        public Text dashText;
        public AudioClip pickupSound, hitSound, boostSound;
        public AudioSource audioSource;
        public string CourseName = "APEX / KART CLUB";
        [Header("Encadrés à l'écran (seul celui des objets est affiché par défaut)")]
        public bool showCourseCard, showSpeedCard, showControlsCard;
        [Tooltip("Petit son à la prise d'une boîte / objet prêt (désactivé quand la roulette a son propre son).")]
        public bool itemBoxSounds = true;
        [Tooltip("Encadré « TAKE THE WHEEL » au début.")]
        public bool showStartHint;
        [Tooltip("Bandeaux de message (BACK ON TRACK, ITEM COLLECTED, TURBO…). Désactivés : seuls les sons restent.")]
        public bool showEventBanners;
        bool wasRolling; float landedAt = -9f;
        float eventUntil;
        string message = "";
        GUIStyle title, small, number, accent, tiny, centered, itemTitle;
        bool hasDriven;
        KartHorn horn;
        void Awake(){horn=GetComponent<KartHorn>();}
        static readonly Color Cream=new(1,.97f,.89f), Dark=new(.025f,.065f,.11f,.94f), Mint=new(.3f,1,.73f);
        void OnEnable() { if (motor) motor.Feedback += OnFeedback; }
        void OnDisable() { if (motor) motor.Feedback -= OnFeedback; }
        void OnFeedback(string text)
        {
            message = text; eventUntil = Time.time + 1.65f;
            if (!audioSource) return;
            bool itemSound = text == "ITEM COLLECTED" || (text.EndsWith(" READY") && text != "TRICK READY");
            if (itemSound && !itemBoxSounds) return;   // la roulette joue déjà son propre son
            var (clip, volume, pitch) = SoundFor(text);
            if (!clip) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

        // ---------------------------------------------------------------- sons par événement
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> sfx = new();
        static AudioClip Sfx(string name)
        {
            if (!sfx.TryGetValue(name, out var c)) { c = Resources.Load<AudioClip>("Audio/Sfx/" + name); sfx[name] = c; }
            return c;
        }
        /// <summary>Son adapté à chaque événement (Resources/Audio/Sfx), avec repli sur les sons d'origine.</summary>
        (AudioClip, float, float) SoundFor(string text)
        {
            float tierPitch = 1 + (motor ? motor.DriftTier * .18f : 0);
            if (text == "DRIFT" || text == "START IN 3" || text == "GO" || text == "BAD START") return (null, 0, 1);
            if (text == "ITEM COLLECTED") return (Sfx("Cadeau") ?? pickupSound, .55f, 1);
            if (text == "TRICK READY") return (Sfx("Figure"), .4f, 1);
            if (text.EndsWith(" READY") && text != "SHIELD READY") return (Sfx("ObjetPret") ?? pickupSound, .45f, 1);
            if (text.StartsWith("DRIFT CHARGE")) return (Sfx("Etincelle") ?? pickupSound, .35f, tierPitch);
            if (text.StartsWith("MINI TURBO")) return (Sfx("MiniTurbo") ?? boostSound, .55f, tierPitch * .9f);
            if (text == "TURBO" || text == "ROCKET START" || text == "SLIPSTREAM BOOST" || text == "PERFECT LANDING") return (Sfx("Turbo") ?? boostSound, .6f, 1);
            if (text == "STAR POWER") return (Sfx("Etoile") ?? boostSound, .6f, 1);
            if (text == "USED GREEN SHELL") return (Sfx("Lancer"), .6f, 1);
            if (text == "USED BANANA") return (Sfx("Banane"), .6f, 1);
            if (text.StartsWith("USED ")) return (null, 0, 1);   // champignon / étoile : leur effet a déjà son son
            if (text == "FROZEN") return (Sfx("Gele") ?? hitSound, .6f, 1);
            if (text == "TARGET HIT") return (Sfx("CibleTouchee"), .6f, 1);
            if (text == "TARGET PROTECTED" || text == "BLOCKED") return (Sfx("Choc") ?? hitSound, .45f, 1.3f);
            if (text.Contains("HIT")) return (Sfx("Touche") ?? hitSound, .6f, 1);
            if (text.Contains("WALL") || text == "BUMP") return (Sfx("Choc") ?? hitSound, .4f, 1);
            if (text == "LAKITU !" || text.StartsWith("RETURNING")) return (Sfx("Repechage"), .45f, 1);
            if (text == "BACK ON TRACK") return (Sfx("Repose"), .5f, 1);
            if (text.StartsWith("LAP ")) return (Sfx("Tour"), .6f, 1);
            if (text == "FINISH") return (Sfx("Arrivee"), .7f, 1);
            if (text.StartsWith("PLOT")) return (Sfx("Plot"), .5f, 1);
            if (text == "CHARGE JUMP") return (Sfx("Figure"), .3f, .8f);
            return (null, 0, 1);
        }
        void Update()
        {
            if(motor.Speed>2)hasDriven=true;
            if (!dashText) return;
            // Plus de bandeaux sur le tableau de bord : seulement l'écran de pause (réglages VR).
            dashText.text=Time.timeScale==0?(motor.input.XRActive?"PAUSE | X : OPTION / GÂCHETTES : RÉGLER | "+kartView.VRSettingLabel:"PAUSE / ÉCHAP POUR REPRENDRE"):showEventBanners&&Time.time<eventUntil?message:"";
        }
        void Styles()
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };title.normal.textColor=Cream;
            small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };small.normal.textColor=new Color(.69f,.8f,.87f);
            tiny=new GUIStyle(small){fontSize=11};
            number = new GUIStyle(title) { fontSize = 64 };
            accent = new GUIStyle(title);accent.normal.textColor=Mint;
            itemTitle=new GUIStyle(title){fontSize=18};
            centered=new GUIStyle(title){alignment=TextAnchor.MiddleCenter};
        }
        void Card(Rect r,Color c)
        {GUI.color=Color.white;GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,Mathf.Min(12,r.height*.5f));}

        void Bar(Rect r,float value,Color color)
        {Card(r,new Color(.15f,.23f,.28f));if(value>.001f)Card(new Rect(r.x,r.y,r.width*Mathf.Clamp01(value),r.height),color);}
        void SpeedLines(float height)
        {
            if(!motor.Boosted||motor.Speed<6||Time.timeScale==0)return;
            Vector2 center=new Vector2(720,height*.48f);
            Matrix4x4 original=GUI.matrix;
            for(int n=0;n<22;n++)
            {
                float angle=n*360f/22+8;
                Vector2 direction=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
                float phase=Mathf.Repeat(Time.time*1.8f+n*.137f,1);
                float distance=Mathf.Lerp(390,850,phase);
                Vector2 start=center+direction*distance;
                GUIUtility.RotateAroundPivot(angle,start);GUI.color=new Color(.8f,.95f,1,(1-phase)*.42f);
                GUI.DrawTexture(new Rect(start.x,start.y,35+phase*90,2),Texture2D.whiteTexture);GUI.matrix=original;
            }
            GUI.color=Color.white;
        }
        void Settings(float h)
        {
            float y=h*.22f;Card(new Rect(430,y,580,420),Dark);
            GUI.Label(new Rect(460,y+20,520,35),"DRIVING SETUP",title);
            motor.assistedDriving=GUI.Toggle(new Rect(460,y+70,500,25),motor.assistedDriving," Assisted corner braking (recommended)");
            GUI.Label(new Rect(460,y+108,500,25),"Wheel rotation range  /  "+motor.input.wheelRange.ToString("F0")+"°",small);
            motor.input.wheelRange=GUI.HorizontalSlider(new Rect(460,y+141,490,20),motor.input.wheelRange,60,180);
            GUI.Label(new Rect(460,y+165,500,25),"Seat height",small);kartView.seatHeight=GUI.HorizontalSlider(new Rect(460,y+195,490,20),kartView.seatHeight,-.12f,.18f);
            GUI.Label(new Rect(460,y+220,500,25),"Wheel reach",small);kartView.wheelDistance=GUI.HorizontalSlider(new Rect(460,y+250,490,20),kartView.wheelDistance,-.12f,.15f);
            kartView.comfortVignette=GUI.Toggle(new Rect(460,y+281,500,25),kartView.comfortVignette," VR comfort vignette");
            if(GUI.Button(new Rect(460,y+326,240,40),"RECENTER / CALIBRATE"))kartView.Recenter();
            if(GUI.Button(new Rect(720,y+326,240,40),"SAVE AND DRIVE")){kartView.SavePreferences();Time.timeScale=1;}
            GUI.Label(new Rect(460,y+378,405,30),"Audio: domasx2 / qubodup (CC0)\nTyre skid: Tom Haigh (CC BY 3.0)",tiny);
            if(GUI.Button(new Rect(865,y+379,95,28),"CREDITS"))Application.OpenURL(System.IO.Path.Combine(Application.streamingAssetsPath,"KartLab-Credits.txt"));
        }

        /// <summary>Case d'objet : roulette qui défile de haut en bas, ralentit puis s'arrête sur l'objet avec un petit rebond.</summary>
        void ItemSlot(KartInventory inv,Rect slot)
        {
            if(wasRolling&&!inv.Rolling)landedAt=Time.time;
            wasRolling=inv.Rolling;
            if(inv.Rolling)
            {
                float dur=Mathf.Max(.05f,inv.rollDuration);
                float u=Mathf.Clamp01((Time.time-inv.RollStartTime)/dur);
                int total=Mathf.Max(6,Mathf.RoundToInt(dur*9f));          // nombre d'objets qui défilent
                float p=total*(1f-Mathf.Pow(1f-u,3f));                       // rapide au début, ralentit à la fin
                int pend=Mathf.Clamp((int)inv.Pending,1,5);
                float cell=slot.height-6;
                GUI.BeginGroup(new Rect(slot.x+3,slot.y+3,slot.width-6,slot.height-6));
                int i0=Mathf.FloorToInt(p);
                float speed=total*3f*Mathf.Pow(1f-u,2f)/dur;                  // objets / seconde
                for(int i=i0-1;i<=i0+2;i++)
                {
                    int kind=1+(((pend-1-total+i)%5)+5)%5;
                    float y=(p-i)*cell;
                    var ic=inv.Icon((ItemKind)kind);
                    if(!ic)continue;
                    float stretch=1f+Mathf.Clamp01(speed/25f)*.25f;              // léger flou de vitesse
                    var r=new Rect(4,y-(cell*stretch-cell)*.5f,cell-8,cell*stretch);
                    GUI.color=new Color(1,1,1,Mathf.Lerp(1f,.75f,Mathf.Clamp01(speed/25f)));
                    GUI.DrawTexture(r,ic,ScaleMode.StretchToFill,true);
                }
                GUI.color=Color.white;
                GUI.EndGroup();
                // reflets haut/bas comme une fenêtre de machine à sous
                Card(new Rect(slot.x,slot.y,slot.width,10),new Color(.05f,.1f,.15f,.65f));
                Card(new Rect(slot.x,slot.yMax-10,slot.width,10),new Color(.05f,.1f,.15f,.65f));
                return;
            }
            var icon=inv.Icon(inv.Held);
            if(icon)
            {
                float k=Mathf.Clamp01((Time.time-landedAt)/.28f);
                float s=1f+.35f*Mathf.Sin(k*Mathf.PI)*(1f-k*.5f);              // petit « pop » à l'arrivée
                float w=(slot.width-2)*s,h=(slot.height-2)*s;
                GUI.DrawTexture(new Rect(slot.center.x-w*.5f,slot.center.y-h*.5f,w,h),icon,ScaleMode.ScaleToFit,true);
            }
            else
            {   // case vide : petit losange discret
                GUI.color=new Color(1,1,1,.12f);
                var c=slot.center;Matrix4x4 m=GUI.matrix;GUIUtility.RotateAroundPivot(45,c);
                GUI.DrawTexture(new Rect(c.x-14,c.y-14,28,28),Texture2D.whiteTexture);GUI.matrix=m;GUI.color=Color.white;
            }
        }

        /// <summary>Case d'objet sans texte : halo doré, fond dégradé, objet au centre et points pour les tirs restants.</summary>
        void ItemCard(KartInventory inv)
        {
            const float size=124, x=1440-size-32, y=28;
            bool full=inv.Held!=ItemKind.None||inv.Rolling;
            float pulse=full?.5f+.5f*Mathf.Sin(Time.time*4f):0f;
            // halo extérieur (doré quand un objet est prêt)
            Color glow=full?new Color(1f,.78f,.25f,.35f+.25f*pulse):new Color(.35f,.75f,1f,.18f);
            Card(new Rect(x-6,y-6,size+12,size+12),glow);
            // anneau
            Card(new Rect(x-2,y-2,size+4,size+4),full?new Color(1f,.85f,.4f,.95f):new Color(.55f,.8f,1f,.7f));
            // fond en deux tons (effet verre)
            Card(new Rect(x,y,size,size),new Color(.05f,.11f,.2f,.96f));
            Card(new Rect(x+4,y+4,size-8,size*.45f),new Color(1,1,1,.06f));
            ItemSlot(inv,new Rect(x+10,y+10,size-20,size-20));
            // tirs restants (fleur de glace) : petits points sous la case
            if(!inv.Rolling&&inv.Charges>1)
            {
                float d=12,gap=8,total=inv.Charges*d+(inv.Charges-1)*gap,sx=x+size*.5f-total*.5f;
                for(int n=0;n<inv.Charges;n++)Card(new Rect(sx+n*(d+gap),y+size+10,d,d),new Color(.6f,.9f,1f,.95f));
            }
        }

        void OnGUI()
        {
            if (!motor || motor.input.XRActive || KartRaceSkills.CinematicActive) return;
            if (title == null) Styles();
            float scale = Screen.width / 1440f;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale,scale,1));
            float h = Screen.height / scale;
            SpeedLines(h);
            if(showCourseCard)
            {
                Card(new Rect(28,26,300,76),Dark);
                GUI.Label(new Rect(46,34,265,30),CourseName,title);
                var recovery=motor.GetComponent<KartRecovery>();
                GUI.Label(new Rect(47,70,265,23),recovery&&recovery.enabled&&recovery.route?"SUNSET CIRCUIT   /   AUTO RETURN ON":"SUNSET CIRCUIT   /   PRACTICE",tiny);
            }
            if(showSpeedCard&&kartView.thirdPerson)
            {
                Card(new Rect(28,h-144,285,116),Dark);
                GUI.Label(new Rect(46,h-146,150,78),(motor.Speed*3.6f).ToString("00"),number);
                GUI.Label(new Rect(171,h-119,115,24),"KM/H",small);
                GUI.Label(new Rect(171,h-92,130,28),motor.Boosted?"BOOST!":motor.Frozen?"FROZEN":"CRUISE",accent);
                Bar(new Rect(48,h-51,242,8),motor.Speed/(motor.topSpeed*motor.boostMultiplier),motor.Boosted?new Color(1,.66f,.17f):Mint);
            }
            var inv=motor.GetComponent<KartInventory>();
            ItemCard(inv);
            if(motor.Drifting||motor.Charging)
            {
                Card(new Rect(520,h-105,400,67),Dark);
                GUI.Label(new Rect(541,h-96,350,28),motor.Drifting?"DRIFT  /  "+(motor.DriftTier==3?"ULTRA":motor.DriftTier==2?"SUPER":"MINI TURBO"):"CHARGE JUMP",itemTitle);
                Bar(new Rect(541,h-58,358,8),motor.Charge/(motor.Drifting?2.1f:.6f),KartEffects.TierColor(motor.DriftTier));
            }
            if(showControlsCard){Card(new Rect(1016,h-110,396,82),Dark);
            GUI.Label(new Rect(1034,h-100,365,67),"WASD DRIVE / SPACE DRIFT / H HORN\nE / Q ITEM  /  C VIEW  /  HOLD R RECOVER\nENTER START PRACTICE  /  ESC SETTINGS",tiny);}
            if(showStartHint && !hasDriven && Time.timeScale>0)
            {
                Card(new Rect(460,h*.30f,520,132),Dark);
                GUI.Label(new Rect(478,h*.30f+12,484,38),"TAKE THE WHEEL",centered);
                var hint=new GUIStyle(small){alignment=TextAnchor.MiddleCenter};
                GUI.Label(new Rect(478,h*.30f+59,484,55),"Hold W to drive. A / D steer. S brakes.\nENTER: 3–2–1 start. Apply throttle in the final second.",hint);
            }
            bool startMsg=KartRaceSkills.CustomCountdownUI&&(message=="START IN 3"||message=="GO"||message=="ROCKET START"||message=="BAD START");
            if(Time.timeScale==0 || (showEventBanners && Time.time<eventUntil && message!="DRIFT" && !startMsg))
            {
                Card(new Rect(470,28,500,50),Dark);
                GUI.Label(new Rect(487,37,466,34),Time.timeScale==0?"PAUSE  /  ÉCHAP POUR REPRENDRE":message,centered);
            }
            var skills=motor.GetComponent<KartRaceSkills>();
            if(skills&&skills.CountingDown&&!KartRaceSkills.CustomCountdownUI){Card(new Rect(650,h*.28f,140,110),Dark);GUI.Label(new Rect(650,h*.28f,140,110),skills.CountdownLabel,new GUIStyle(number){alignment=TextAnchor.MiddleCenter});}
            if(Time.timeScale==0)Settings(h);
            if (motor.Resetting && !motor.Rescuing) {GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,1440,h),Texture2D.whiteTexture);GUI.color=Color.white;}
        }
    }
}
