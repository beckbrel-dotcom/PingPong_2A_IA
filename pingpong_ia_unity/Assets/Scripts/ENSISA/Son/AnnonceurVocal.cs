using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// La voix du speaker de la salle. Elle annonce le début du match, la
    /// fin de chaque manche (vainqueur, score, manches) et la victoire.
    /// Les phrases sont des enregistrements de synthèse vocale rangés dans
    /// Resources/Voix ; l'annonceur les enchaîne.
    ///
    /// Pour que la phrase soit fluide, les morceaux sont programmés sur
    /// l'horloge audio (PlayScheduled) en alternant deux sources : le morceau
    /// suivant démarre exactement à la fin du précédent, plus une pause
    /// naturelle (courte après une virgule, plus longue en fin de phrase).
    /// Avant, on attendait qu'un morceau soit fini, image par image, ce qui
    /// laissait des trous irréguliers.
    /// </summary>
    public class AnnonceurVocal : MonoBehaviour
    {
        private struct Morceau
        {
            public AudioClip clip;
            public float pauseApres;
        }

        private const float VOLUME = 1f;
        private const float FONDU = 0.08f;

        // Pauses entre les morceaux, en secondes.
        private const float VIRGULE = 0.10f;
        private const float POINT = 0.32f;
        private const float MOT = 0.04f;

        private readonly AudioSource[] _sources = new AudioSource[2];
        private int _suivante;
        private readonly Queue<Morceau> _file = new Queue<Morceau>();
        private double _prochainDepart;   // horloge audio (AudioSettings.dspTime)
        private double _debutParole;      // moment où la voix commence vraiment
        private float _fondu;             // > 0 : la phrase en cours s'éteint avant d'être coupée

        /// <summary>Vrai pendant que le speaker parle : les effets baissent un peu.</summary>
        public static bool Parle { get; private set; }

        /// <summary>
        /// Vrai tant qu'une annonce est en attente ou en cours. Le match attend
        /// la fin de l'annonce avant de servir : la voix ne dit plus « Mina au
        /// service » alors que l'échange a déjà commencé.
        /// </summary>
        public static bool Occupe { get; private set; }

        private void Awake()
        {
            for (int i = 0; i < 2; i++)
            {
                AudioSource s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.volume = VOLUME;
                s.priority = 0;   // la voix n'est jamais coupée au profit d'un effet
                _sources[i] = s;
            }
        }

        private static AudioClip Clip(string cle)
        {
            return Resources.Load<AudioClip>("Voix/" + cle);
        }

        private void Ajouter(string cle, float pauseApres)
        {
            AudioClip c = Clip(cle);
            if (c == null) return;
            if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
            _file.Enqueue(new Morceau { clip = c, pauseApres = pauseApres });
        }

        private bool EnTrainDeJouer()
        {
            return _sources[0].isPlaying || _sources[1].isPlaying;
        }

        /// <summary>Coupe la parole au speaker (nouveau match, retour au menu).</summary>
        public void Taire()
        {
            _file.Clear();
            // Fondu de 80 ms au lieu d'un arrêt net (qui fait « clac »).
            if (EnTrainDeJouer()) _fondu = FONDU;
        }

        /// <summary>Commence une nouvelle annonce après un court délai.</summary>
        private void Commencer(float delai)
        {
            Taire();
            _prochainDepart = AudioSettings.dspTime + delai + (_fondu > 0f ? FONDU : 0f);
            _debutParole = _prochainDepart;
        }

        private void Score(int a, int b, float pauseApres)
        {
            if (Clip("score_" + a + "_" + b) != null)
            {
                Ajouter("score_" + a + "_" + b, pauseApres);
                return;
            }
            // Score inhabituel : on le dit chiffre par chiffre.
            Ajouter("nb_" + Mathf.Clamp(a, 0, 30), MOT);
            Ajouter("mot_a", MOT);
            Ajouter("nb_" + Mathf.Clamp(b, 0, 30), pauseApres);
        }

        /// <summary>
        /// Score en manches, du point de vue de celui qui vient de gagner la
        /// manche (« Une manche à deux » s'il est encore mené). Avant, on disait
        /// toujours le plus grand nombre d'abord, ce qui contredisait le jeu.
        /// </summary>
        private void Manches(int gagnant, int perdant)
        {
            Ajouter("manches_" + Mathf.Clamp(gagnant, 0, 3) + "_" + Mathf.Clamp(perdant, 0, 3), 0f);
        }

        /// <summary>« Mesdames et messieurs, bienvenue ! … Mina au service. »</summary>
        public void Debut(int personnageServeur)
        {
            Commencer(0.6f);
            Ajouter("bienvenue", POINT);
            Ajouter("nom_service_" + personnageServeur, 0f);
        }

        /// <summary>« Fin de la première manche ! Mina remporte la manche, onze à sept. Une manche à zéro. »</summary>
        public void FinDeManche(int numero, int personnageGagnant, int pointsGagnant, int pointsPerdant,
                                int manchesGagnant, int manchesPerdant)
        {
            Commencer(0.5f);
            Ajouter("manche_fin_" + Mathf.Clamp(numero, 1, 5), POINT);
            Ajouter("nom_manche_" + personnageGagnant, VIRGULE);
            Score(pointsGagnant, pointsPerdant, POINT);
            Manches(manchesGagnant, manchesPerdant);
        }

        /// <summary>« Jeu, set et match ! Mina remporte la partie, onze à sept. Deux manches à zéro. »</summary>
        public void FinDeMatch(int personnageGagnant, int pointsGagnant, int pointsPerdant,
                               int manchesGagnant, int manchesPerdant)
        {
            Commencer(0.9f);
            Ajouter("nom_match_" + personnageGagnant, VIRGULE);
            Score(pointsGagnant, pointsPerdant, POINT);
            if (manchesGagnant > 1) Manches(manchesGagnant, manchesPerdant);
        }

        private void OnDisable()
        {
            Parle = false;
            Occupe = false;
        }

        private void Update()
        {
            bool muet = !ReglagesPartie.son;
            for (int i = 0; i < 2; i++) _sources[i].mute = muet;

            // Fin d'une phrase interrompue : on baisse le son, puis on coupe.
            if (_fondu > 0f)
            {
                _fondu -= Time.unscaledDeltaTime;
                float v = VOLUME * Mathf.Clamp01(_fondu / FONDU);
                for (int i = 0; i < 2; i++) _sources[i].volume = v;
                if (_fondu <= 0f)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        _sources[i].Stop();
                        _sources[i].volume = VOLUME;
                    }
                }
                Parle = true;
                Occupe = ReglagesPartie.son;
                return;
            }

            // Programme le morceau suivant un peu à l'avance sur l'horloge audio,
            // pour qu'il démarre pile au bon moment (aucun trou, aucun chevauchement).
            double maintenant = AudioSettings.dspTime;
            if (_file.Count > 0 && _prochainDepart - maintenant < 0.25)
            {
                Morceau m = _file.Dequeue();
                if (_prochainDepart < maintenant + 0.02) _prochainDepart = maintenant + 0.02;
                AudioSource s = _sources[_suivante];
                _suivante = 1 - _suivante;
                s.Stop();
                s.volume = VOLUME;
                s.clip = m.clip;
                s.PlayScheduled(_prochainDepart);
                _prochainDepart += (double)m.clip.samples / m.clip.frequency + m.pauseApres;
            }

            // Les effets ne baissent que quand la voix parle vraiment : avant,
            // ils baissaient dès la programmation de l'annonce, ce qui étouffait
            // la clameur et les applaudissements de la victoire.
            Parle = (EnTrainDeJouer() || _file.Count > 0) && maintenant >= _debutParole - 0.1;
            Occupe = ReglagesPartie.son && (EnTrainDeJouer() || _file.Count > 0);
        }
    }
}
