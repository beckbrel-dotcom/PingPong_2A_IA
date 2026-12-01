using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Joue les effets sonores sur plusieurs voix (une AudioSource par son).
    ///
    /// Avant, chaque script jouait tous ses sons sur une seule AudioSource et
    /// changeait son « pitch » à chaque nouveau son : les sons encore en cours
    /// changeaient brutalement de hauteur (grincements, glissements). Ici,
    /// chaque son a sa voix et sa hauteur propres.
    ///
    /// Le lecteur évite aussi les rafales (le même son relancé plusieurs fois
    /// dans la même fraction de seconde, ce qui sature) et limite le nombre
    /// de sons simultanés.
    /// </summary>
    public class LecteurSons : MonoBehaviour
    {
        private const int NB_VOIX = 10;

        /// <summary>Volume global des effets (laisse de la place à la voix du speaker).</summary>
        public float volumeGeneral = 0.8f;

        /// <summary>Le son ne dépend pas du volume de l'AudioListener (générique, shows).</summary>
        public bool ignorerVolumeEcoute;

        private readonly List<AudioSource> _voix = new List<AudioSource>();
        private readonly List<float> _volumes = new List<float>();
        private readonly Dictionary<AudioClip, float> _dernierDepart = new Dictionary<AudioClip, float>();
        private float _attenuation = 1f;   // baisse quand le speaker parle

        private AudioSource NouvelleVoix()
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            s.ignoreListenerVolume = ignorerVolumeEcoute;
            s.priority = 128;
            _voix.Add(s);
            _volumes.Add(0f);
            return s;
        }

        /// <summary>
        /// Joue un son. <paramref name="intervalleMin"/> : délai minimal (en
        /// secondes, temps réel) entre deux départs du même son.
        /// </summary>
        public void Jouer(AudioClip clip, float volume, float hauteur = 1f, float intervalleMin = 0.035f)
        {
            if (clip == null || !ReglagesPartie.son || !isActiveAndEnabled) return;

            float maintenant = Time.unscaledTime;
            float dernier;
            if (_dernierDepart.TryGetValue(clip, out dernier) && maintenant - dernier < intervalleMin) return;
            _dernierDepart[clip] = maintenant;

            AudioSource s = VoixLibre();
            s.ignoreListenerVolume = ignorerVolumeEcoute;
            s.Stop();
            s.clip = clip;
            s.pitch = Mathf.Clamp(hauteur, 0.25f, 3f);
            float v = Mathf.Clamp01(volume * volumeGeneral);
            _volumes[_voix.IndexOf(s)] = v;
            s.volume = v * _attenuation;
            s.time = 0f;
            s.Play();
        }

        /// <summary>Une voix inoccupée, sinon celle dont le son est le plus avancé.</summary>
        private AudioSource VoixLibre()
        {
            AudioSource plusAvancee = null;
            float meilleur = -1f;
            for (int i = 0; i < _voix.Count; i++)
            {
                AudioSource s = _voix[i];
                if (!s.isPlaying) return s;
                float avance = s.clip != null && s.clip.length > 0f ? s.time / s.clip.length : 1f;
                if (avance > meilleur)
                {
                    meilleur = avance;
                    plusAvancee = s;
                }
            }
            if (_voix.Count < NB_VOIX) return NouvelleVoix();
            return plusAvancee;
        }

        public void ToutArreter()
        {
            for (int i = 0; i < _voix.Count; i++) _voix[i].Stop();
        }

        private void Update()
        {
            bool muet = !ReglagesPartie.son;
            _attenuation = Mathf.MoveTowards(_attenuation, AnnonceurVocal.Parle ? 0.45f : 1f,
                                             Time.unscaledDeltaTime * 3f);
            for (int i = 0; i < _voix.Count; i++)
            {
                _voix[i].mute = muet;
                _voix[i].volume = _volumes[i] * _attenuation;
            }
        }
    }
}
