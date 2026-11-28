using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KartLab
{
    /// <summary>Presentation only: never applies forces or moves the XR head.</summary>
    public class KartCockpit : MonoBehaviour
    {
        public KartMotor motor;
        public KartView view;
        public Transform wheel, dashboard, heldMount;
        public Text speedText, statusText, itemText;
        public Image[] revLights;
        public GameObject[] itemModels;
        public Transform[] wheelPivots, wheelMeshes;
        public Transform column, exteriorColumn, exteriorWheel;
        public float columnLength;
        public Vector3 wheelPosition=new(0,.771f,.321f);
        /// <summary>Vrai quand une main VR tient l'objet : on le cache sur le tableau de bord.</summary>
        [System.NonSerialized] public bool itemInHand;
        /// <summary>VR : les mains tiennent le volant, il prend exactement l'angle des mains (degrés).</summary>
        [System.NonSerialized] public bool handsOnWheel;
        [System.NonSerialized] public float handWheelAngle;
        float steeringAngle, roll;
        Vector3[] itemBaseScales;
        bool wasRolling; float landedAt = -9f;
        void Start()
        {
            // Modèles perso (Resources/ItemModels) : remplacent les objets posés sur le tableau de bord.
            if (itemModels == null || !heldMount) return;
            for (int k = 1; k < itemModels.Length && k <= 5; k++)
            {
                var custom = ItemModels.Spawn((ItemKind)k, heldMount, .2f);
                if (!custom) continue;
                if (itemModels[k]) itemModels[k].SetActive(false);
                custom.SetActive(false);
                itemModels[k] = custom;
            }
        }
        void LateUpdate()
        {
            if(!motor || !view)return;
            float dt=Time.deltaTime;
            // En VR, le volant tourne d'autant que les mains (plage de braquage réglable).
            float lockDegrees=motor.input&&motor.input.XRActive?motor.input.wheelRange:85;
            // Mains sur le volant : il suit les mains sans retard (sinon on « lâche » visuellement le volant).
            steeringAngle=handsOnWheel?handWheelAngle:Mathf.Lerp(steeringAngle,-motor.Steering*lockDegrees,1-Mathf.Exp(-12*dt));
            if(wheel) {wheel.localPosition=wheelPosition+Vector3.forward*view.wheelDistance;wheel.localRotation=Quaternion.Euler(45,0,0)*Quaternion.Euler(0,0,steeringAngle);}
            if(wheel&&exteriorWheel){exteriorWheel.localPosition=wheel.localPosition;exteriorWheel.localRotation=wheel.localRotation;}
            UpdateColumn(column);UpdateColumn(exteriorColumn);
            // Instruments stay bolted to the cowl, including in VR.
            roll=Mathf.Repeat(roll+Vector3.Dot(motor.Body.linearVelocity,motor.transform.forward)/.275f*Mathf.Rad2Deg*dt,360);
            for(int n=0;n<wheelMeshes.Length;n++)
            {if(wheelPivots[n])wheelPivots[n].localRotation=Quaternion.Euler(0,n%4<2?motor.Steering*28:0,0);if(wheelMeshes[n])wheelMeshes[n].localRotation=Quaternion.Euler(roll,0,0);}
            var inv=motor.GetComponent<KartInventory>();var skills=motor.GetComponent<KartRaceSkills>();
            if(speedText)speedText.text=$"<size=60>{motor.Speed*3.6f:00}</size> <size=16>KM/H</size>";
            // Tableau de bord épuré : seulement le décompte / la pause, et le nombre de tirs restants.
            if(statusText)statusText.text=Time.timeScale==0?"PAUSE":skills&&skills.CountingDown?skills.CountdownLabel:"";
            if(itemText)itemText.text=!inv.Rolling&&inv.Charges>1?"×"+inv.Charges:"";
            for(int n=0;n<revLights.Length;n++)if(revLights[n])
            {float value=motor.Drifting?motor.Charge/2.1f:motor.Speed/motor.topSpeed;revLights[n].color=value>(n+.5f)/revLights.Length?(motor.Drifting?KartEffects.TierColor(motor.DriftTier):n>6?new Color(1,.25f,.09f):new Color(.3f,1,.75f)):new Color(.08f,.13f,.16f);}
            UpdateItemDisplay(inv);
            if(heldMount)heldMount.localRotation=Quaternion.Euler(0,Time.time*35,0);
        }
        /// <summary>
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
        void UpdateColumn(Transform shaft)
        {
            if(!wheel||!shaft||columnLength<=.01f)return;
            var axis=wheel.localPosition-shaft.localPosition;
            shaft.localRotation=Quaternion.LookRotation(axis);
            shaft.localScale=new Vector3(1,1,axis.magnitude/columnLength);
        }
    }
}
