using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace KartLab
{
    public class KartView : MonoBehaviour
    {
        public KartMotor motor;
        public Camera view;
        public Transform trackingSpace, wheel;
        public GameObject cockpit;
        public GameObject exterior;
        public Vector3 seat = new(0, 1.22f, -.30f);
        [Tooltip("En VR, avance (m) la tête vers le volant pour qu'il soit à portée de bras.")]
        public float vrSeatForward = .30f;
        [Tooltip("En VR, la tête reste fixe dans le siège : seule la rotation du casque est suivie (se pencher ne déplace pas la vue).")]
        public bool vrLockHeadPosition = true;
        [Tooltip("En VR, lissage de la hauteur de la tête (plus petit = plus doux). Gomme les secousses de la route.")]
        public float vrHeightSmoothing = 10f;
        [Tooltip("En VR, écart maximal (m) entre la tête lissée et le siège : sur les pentes la tête suit le kart au lieu de s'enfoncer dedans.")]
        public float vrMaxHeightLag = .02f;
        [Tooltip("En VR, résolution de rendu (1 = native). Plus bas = plus fluide, évite les écrans blancs quand on tourne vite la tête.")]
        [Range(.5f,1.2f)] public float vrRenderScale = .8f;
        bool renderScaleApplied;
        [Tooltip("Profil de rendu allégé utilisé uniquement en VR (Resources/VR/VR_RPAsset) : ombres réduites, sans SSAO ni HDR.")]
        public string vrPipelineResource = "VR/VR_RPAsset";
        RenderPipelineAsset previousPipeline;
        bool pipelineSwapped;
        void ApplyVRPerformance()
        {
            XRSettings.eyeTextureResolutionScale = vrRenderScale;
            var vrAsset = Resources.Load<RenderPipelineAsset>(vrPipelineResource);
            if (vrAsset) { previousPipeline = QualitySettings.renderPipeline; QualitySettings.renderPipeline = vrAsset; pipelineSwapped = true; }
            // Pas de post-traitements dans le casque (flou de mouvement, grain, etc. donnent la nausée et coûtent cher).
            var cameraData = view.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData) { cameraData.renderPostProcessing = false; cameraData.renderShadows = true; }
            view.allowHDR = false;
        }
        void RestorePipeline()
        {
            if (pipelineSwapped) { QualitySettings.renderPipeline = previousPipeline; pipelineSwapped = false; }
        }
        void OnApplicationQuit() => RestorePipeline();
        float smoothSeatY;
        bool seatSmoothed;
        float previousSpeed, accelerationBlend;
        public bool thirdPerson = false;
        public float wheelDistance, seatHeight;
        public void Recenter(){calibrated=false;motor.input.Recalibrate();}
        public void SavePreferences(){PlayerPrefs.SetInt("KartAssist",motor.assistedDriving?1:0);PlayerPrefs.SetFloat("KartSeat",seatHeight);PlayerPrefs.SetFloat("KartWheelDistance",wheelDistance);PlayerPrefs.SetFloat("KartWheelRange",motor.input.wheelRange);PlayerPrefs.SetInt("KartComfort",comfortVignette?1:0);PlayerPrefs.Save();}
        public bool comfortVignette = true;
        /// <summary>Après l'arrivée (podium, crédits, résultats) : le bouton pause est ignoré, sinon B/Échap figeait la fin de course.</summary>
        public static bool PauseLocked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetPauseLock() => PauseLocked = false;
        public Shader fadeShader, vignetteShader;
        bool oldCamera, oldPause, calibrated, oldMenuUse, oldMenuSkill;
        int vrSetting;
        public string VRSettingLabel => vrSetting switch{0=>"ASSIST "+motor.assistedDriving,1=>"STEERING "+motor.input.wheelRange.ToString("F0"),2=>"SEAT "+seatHeight.ToString("F2"),3=>"REACH "+wheelDistance.ToString("F2"),4=>"VIGNETTE "+comfortVignette,_=>"RIGHT PRIMARY: RECENTER"};
        Vector3 headOrigin;
        Quaternion headYaw;
        Material fadeMaterial;
        GameObject fadeQuad;
        GameObject vignetteQuad;
        Material vignetteMaterial;
        Texture2D vignetteTexture;
        float speedBlend, boostBlend;
        Quaternion cameraHeading;
        bool cameraInitialized;
        void Start()
        {
            view.nearClipPlane = .04f;
            // Mains VR : volant à une ou deux mains, objets à attraper et lancer (kart du joueur uniquement).
            if (!motor.input.useExternalInput && !GetComponent<KartVRHands>())
                gameObject.AddComponent<KartVRHands>().Init(this);
            if(!motor.input.useExternalInput)
            {
                // Version 2 des réglages : volant VR moins nerveux (120°) et vignette de confort réactivée.
                if(PlayerPrefs.GetInt("KartPrefsVersion",0)<3){PlayerPrefs.SetFloat("KartWheelRange",90);PlayerPrefs.SetInt("KartComfort",PlayerPrefs.GetInt("KartComfort",1));PlayerPrefs.SetInt("KartPrefsVersion",3);PlayerPrefs.Save();}
                motor.assistedDriving=PlayerPrefs.GetInt("KartAssist",1)==1;seatHeight=0;wheelDistance=0;   // siège verrouillé
                motor.input.wheelRange=PlayerPrefs.GetFloat("KartWheelRange",90);comfortVignette=PlayerPrefs.GetInt("KartComfort",1)==1;
            }
            fadeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fadeQuad.name = "Reset fade";
            Destroy(fadeQuad.GetComponent<Collider>());
            fadeQuad.transform.SetParent(view.transform, false);
            fadeQuad.transform.localPosition = new Vector3(0, 0, .08f);
            fadeQuad.transform.localScale = Vector3.one;
            fadeMaterial = new Material(fadeShader ? fadeShader : Shader.Find("Unlit/Color"));
            fadeMaterial.color = Color.black;
            fadeMaterial.renderQueue = 4000;
            fadeQuad.GetComponent<MeshRenderer>().sharedMaterial = fadeMaterial;
            fadeQuad.SetActive(false);
            vignetteQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            vignetteQuad.name = "Comfort peripheral dimming";
            Destroy(vignetteQuad.GetComponent<Collider>());
            vignetteQuad.transform.SetParent(view.transform,false);
            vignetteQuad.transform.localPosition = new Vector3(0,0,.09f);
            vignetteQuad.transform.localScale = new Vector3(.28f,.28f,1);
            vignetteTexture = new Texture2D(128,128,TextureFormat.RGBA32,false);
            for(int y=0;y<128;y++)for(int x=0;x<128;x++)
            {
                float distance = Vector2.Distance(new Vector2(x/127f,y/127f),Vector2.one*.5f)*2;
                vignetteTexture.SetPixel(x,y,new Color(0,0,0,Mathf.SmoothStep(0,.85f,Mathf.InverseLerp(.36f,.9f,distance))));
            }
            vignetteTexture.Apply();
            vignetteMaterial = new Material(vignetteShader ? vignetteShader : Shader.Find("Unlit/Transparent"));
            vignetteMaterial.mainTexture = vignetteTexture;vignetteMaterial.renderQueue=3900;
            vignetteQuad.GetComponent<MeshRenderer>().sharedMaterial=vignetteMaterial;
            vignetteQuad.SetActive(false);
        }
        void Update()
        {
            var i = motor.input.Current;
            if (i.camera && !oldCamera && !motor.input.XRActive) thirdPerson = !thirdPerson;
            if (PauseLocked) { if (Time.timeScale == 0) Time.timeScale = 1; }
            else if (i.pause && !oldPause){Time.timeScale = Time.timeScale == 0 ? 1 : 0;if(Time.timeScale>0)SavePreferences();}
            if(motor.input.XRActive&&Time.timeScale==0)
            {
                // Siège verrouillé : pas de réglage de hauteur ni de profondeur (2 et 3), ils décalaient le volant par rapport aux mains.
                if(i.use&&!oldMenuUse){vrSetting=(vrSetting+1)%6;if(vrSetting==2||vrSetting==3)vrSetting=4;}
                float change=(i.throttle-i.brake)*Time.unscaledDeltaTime;
                if(vrSetting==0&&i.skill&&!oldMenuSkill)motor.assistedDriving=!motor.assistedDriving;
                if(vrSetting==1)motor.input.wheelRange=Mathf.Clamp(motor.input.wheelRange+change*40,60,180);
                if(vrSetting==2)seatHeight=Mathf.Clamp(seatHeight+change*.08f,-.12f,.18f);
                if(vrSetting==3)wheelDistance=Mathf.Clamp(wheelDistance+change*.08f,-.12f,.15f);
                if(vrSetting==4&&i.skill&&!oldMenuSkill)comfortVignette=!comfortVignette;
                if(vrSetting==5&&i.skill&&!oldMenuSkill)Recenter();
            }
            oldMenuUse=i.use;oldMenuSkill=i.skill;
            oldCamera = i.camera; oldPause = i.pause;
        }
        void LateUpdate()
        {
            bool xr = motor.input.XRActive;
            if (xr && !renderScaleApplied) { ApplyVRPerformance(); renderScaleApplied = true; }
            if (xr)
            {
                var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                bool tracked = head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p)
                    && (!head.TryGetFeatureValue(CommonUsages.isTracked, out bool valid) || valid);
                head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q);
                if (tracked)
                {
                    if (!calibrated)
                    {
                        headOrigin = p;
                        headYaw = Quaternion.Euler(0, q.eulerAngles.y, 0);
                        calibrated = true;
                    }
                    // Confort : l'horizon reste à plat (on ne suit que le cap du kart, pas ses bascules sur les pentes et les bosses),
                    // et la hauteur est légèrement lissée pour gommer les petites secousses.
                    Quaternion level = Quaternion.Euler(0, motor.transform.eulerAngles.y, 0);
                    Vector3 seatWorld = motor.transform.TransformPoint(seat+Vector3.up*seatHeight+Vector3.forward*vrSeatForward);
                    if (!seatSmoothed || motor.Resetting) { smoothSeatY = seatWorld.y; seatSmoothed = true; }
                    smoothSeatY = Mathf.Lerp(smoothSeatY, seatWorld.y, 1 - Mathf.Exp(-vrHeightSmoothing * Time.deltaTime));
                    // Le lissage ne gomme que les petites secousses : jamais plus de quelques cm de retard (montées, descentes, sauts).
                    smoothSeatY = Mathf.Clamp(smoothSeatY, seatWorld.y - vrMaxHeightLag, seatWorld.y + vrMaxHeightLag);
                    seatWorld.y = smoothSeatY;
                    trackingSpace.SetPositionAndRotation(seatWorld - level * Quaternion.Inverse(headYaw) * headOrigin,
                        level * Quaternion.Inverse(headYaw));
                    view.transform.SetParent(trackingSpace, false);
                    // Tête fixe : la position reste celle du calibrage (place du pilote), seule l'orientation suit le casque.
                    view.transform.SetLocalPositionAndRotation(vrLockHeadPosition ? headOrigin : p, q);
                }
            }
            else
            {
                calibrated = false;
                view.transform.SetParent(null);
                float dt=Time.deltaTime;
                speedBlend=Mathf.Lerp(speedBlend,Mathf.Clamp01(motor.Speed/motor.topSpeed),1-Mathf.Exp(-5*dt));
                boostBlend=Mathf.Lerp(boostBlend,motor.Boosted?1:0,1-Mathf.Exp(-7*dt));
                view.fieldOfView=Mathf.Lerp(65,76,speedBlend)+boostBlend*10;
                if(!cameraInitialized || motor.Resetting){cameraHeading=motor.transform.rotation;cameraInitialized=true;}
                cameraHeading=Quaternion.Slerp(cameraHeading,motor.transform.rotation,1-Mathf.Exp(-14*dt));
                if(thirdPerson)
                {
                    float distance=Mathf.Lerp(4.8f,5.6f,speedBlend)+boostBlend*.8f;
                    Vector3 offset=new Vector3(-motor.Steering*.12f,2.65f,-distance);
                    view.transform.position=motor.transform.position+cameraHeading*offset;
                    Vector3 aim=motor.transform.position+Vector3.up*1.05f+motor.transform.forward*(1.7f+speedBlend);
                    view.transform.rotation=Quaternion.LookRotation(aim-view.transform.position,Vector3.up);
                }
                else
                {
                    view.transform.position=motor.transform.TransformPoint(seat+Vector3.up*seatHeight);
                    view.transform.rotation=motor.transform.rotation*Quaternion.Euler(8,0,0);
                }
            }
            if (cockpit) cockpit.SetActive(xr || !thirdPerson);
            if (exterior) exterior.SetActive(!xr && thirdPerson);

            // Fondu au noir seulement pour l'ancien retour instantané ; le repêchage par Lakitu se voit en entier.
            if (fadeQuad) fadeQuad.SetActive(motor.Resetting && !motor.Rescuing);
            // Vignette de confort : dans les virages, au turbo et pendant les fortes accélérations / freinages.
            float accel = Time.deltaTime > 0 ? Mathf.Abs(motor.Speed - previousSpeed) / Time.deltaTime : 0;
            previousSpeed = motor.Speed;
            accelerationBlend = Mathf.Lerp(accelerationBlend, accel, 1 - Mathf.Exp(-6 * Time.deltaTime));
            if (vignetteQuad) vignetteQuad.SetActive(xr && comfortVignette && motor.Speed > 3 && (Mathf.Abs(motor.input.Current.steering) > .2f || motor.Boosted || accelerationBlend > 3f || motor.Drifting) || xr && comfortVignette && motor.Rescuing);
        }
        void OnDestroy()
        {
            RestorePipeline(); Time.timeScale = 1; if (fadeMaterial) Destroy(fadeMaterial); if(vignetteMaterial)Destroy(vignetteMaterial);if(vignetteTexture)Destroy(vignetteTexture); }
    }
}
