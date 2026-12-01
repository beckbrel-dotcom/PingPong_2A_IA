using UnityEngine;

namespace PingPongIA
{
    // =========================================================================
    //  MODÈLE POUR AJOUTER UNE IA — à copier (ex. IA_Prenom.cs) et à compléter
    // =========================================================================
    //
    //  1. Copier ce fichier, renommer la classe (ex. IAPrenom).
    //  2. La déclarer dans ProfilsIA.Liste (IALibre.cs) : décommenter le bloc
    //     « AJOUTER UNE IA » et mettre creer = () => new IAPrenom().
    //  3. Écrire l'apprentissage dans les méthodes ci-dessous.
    //  4. Entraîner, puis lancer le tournoi (voir GUIDE_IA.md).
    //
    //  Règle : IA SANS MODÈLE. N'utiliser que ce que les méthodes reçoivent et
    //  la récompense. Interdit : SimulateurBalle, ConfigJeu, GestionnaireMatch,
    //  et toute règle écrite à la main. Toutes les actions restent permises.
    //
    //  Telle quelle, cette IA joue AU HASARD : elle sert de point de départ.
    //  Exemple complet (Q-learning) : la classe AgentIA dans IALibre.cs.
    // =========================================================================
    public class IAModele : JoueurIA
    {
        // La mémoire est « static » : les deux côtés de la table la partagent
        // pendant l'entraînement (elle apprend en jouant contre elle-même).
        private static long _pointsJoues;

        /// <summary>
        /// Où mettre la raquette. Appelé à chaque regard sur la balle.
        /// balle, vitesse : dans le repère de l'IA (x = distance au filet de
        /// son côté, y = hauteur, z = largeur ; vitesse.x > 0 : la balle arrive).
        /// raquette : où est sa raquette, dans le même repère.
        /// </summary>
        protected override Vector3 Placer(Vector3 balle, Vector3 vitesse, Vector3 raquette)
        {
            // TODO : choisir le déplacement à partir de ce qui est appris.
            // Telle quelle, elle bouge sa raquette au hasard.
            float pas = VITESSE * profil.reaction;
            return raquette + new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * pas;
        }

        /// <summary>La balle touche la raquette : quel coup jouer ?</summary>
        protected override CoupIA ChoisirCoup(Vector3 balle, Vector3 vitesse)
        {
            // TODO : choisir le coup à partir de ce qui est appris.
            // Telle quelle, elle joue n'importe quel coup : toutes les actions sont permises.
            return CoupAuHasard();
        }

        /// <summary>C'est à elle de servir.</summary>
        protected override CoupIA ChoisirService(Vector3 balle)
        {
            // TODO : choisir le service à partir de ce qui est appris.
            return CoupAuHasard();
        }

        /// <summary>
        /// Un coup quelconque : vers l'avant ou l'arrière, le haut ou le bas,
        /// les côtés, coupé ou lifté (l'environnement limite la vitesse à 12 m/s).
        /// </summary>
        private static CoupIA CoupAuHasard()
        {
            return new CoupIA(Random.Range(-3f, 12f),       // vers l'adversaire (m/s ; négatif : vers l'arrière)
                              Random.Range(-3f, 4.5f),      // vers le haut (m/s ; négatif : vers le bas)
                              Random.Range(-2f, 2f),        // sur le côté (m/s)
                              Random.Range(-150f, 150f));   // effet (rad/s) : coupé < 0 < lifté
        }

        /// <summary>Fin du point : +1 si gagné, -1 sinon. C'est ici qu'elle apprend.</summary>
        protected override void Recompense(bool gagne)
        {
            if (!apprendre) return;   // pendant le tournoi, on n'apprend pas
            _pointsJoues++;
            // TODO : mettre à jour ce qui est appris avec la récompense (gagne ? +1 : -1).
        }

        // --- Mémoire : ce qui est enregistré après l'entraînement ---------------
        public override string Sauvegarder() { return "IA_MODELE 1\n" + _pointsJoues + "\n"; }

        public override void Charger(string texte)
        {
            string[] l = texte.Split('\n');
            if (l.Length >= 2 && l[0].Trim() == "IA_MODELE 1") long.TryParse(l[1].Trim(), out _pointsJoues);
        }

        public override string Experience { get { return _pointsJoues + " points appris"; } }
    }
}
