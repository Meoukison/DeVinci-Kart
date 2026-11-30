using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>Musique « Super Star » pendant que le joueur est invincible (étoile), avec un fondu à la fin.</summary>
    [RequireComponent(typeof(KartMotor))]
    public class StarMusic : MonoBehaviour
    {
        public float volume = .8f;
        KartMotor motor;
        AudioSource source;
        bool wasStar;

        void Awake()
        {
            motor = GetComponent<KartMotor>();
            source = gameObject.AddComponent<AudioSource>();
            source.clip = DKFx.Clip("Audio/Musique/SuperStar");
            source.spatialBlend = 0f; source.loop = true; source.playOnAwake = false; source.volume = 0f;
        }

        void Update()
        {
            bool star = motor.Invincible;
            if (star && !wasStar && source.clip) { source.time = 0f; source.volume = volume; source.Play(); }
            if (!star && source.isPlaying)
            {
                source.volume = Mathf.MoveTowards(source.volume, 0f, Time.deltaTime * 1.6f);
                if (source.volume <= 0f) source.Stop();
            }
            else if (star) source.volume = volume;
            wasStar = star;
        }
    }
}
