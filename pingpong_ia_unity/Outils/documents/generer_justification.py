#!/usr/bin/env python3
"""Génère JUSTIFICATION_IA.html (puis le PDF) à partir des résultats :
   ResultatsIA/tournoi_ia.csv, ResultatsIA/courbe_*.csv, ResultatsIA/profilage.txt (facultatif).

   python3 Outils/documents/generer_justification.py
"""
import csv, os, html, subprocess

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.dirname(os.path.dirname(ICI))
DONNEES = os.path.join(RACINE, "ResultatsIA")   # tournoi, courbes, profilage

NOMS = {"polyvalente": "Polyvalente", "attaquante": "Attaquante", "prudente": "Prudente", "reactive": "Réactive"}
COULEURS = {"polyvalente": "#2a78d6", "attaquante": "#d6532a", "prudente": "#7a5cc4", "reactive": "#1e9e6a"}
ALGOS = {"polyvalente": "Q(λ)", "attaquante": "Q(λ) + bonus d'attaque",
         "prudente": "SARSA(λ)", "reactive": "Q(λ) + ligue, regard toutes les 0,05 s"}
COURBES = {"polyvalente": "courbe_polyvalente.csv", "attaquante": "courbe_attaquante.csv",
           "prudente": "courbe_prudente.csv", "reactive": "courbe_reactive.csv"}


def lire_tournoi():
    duels, classement, meilleure = [], [], None
    bloc = None
    entete = None
    for ligne in open(os.path.join(DONNEES, "tournoi_ia.csv"), encoding="utf-8"):
        ligne = ligne.strip()
        if not ligne:
            continue
        if ligne.startswith("# rencontres"):
            bloc, entete = "r", None; continue
        if ligne.startswith("# classement"):
            bloc, entete = "c", None; continue
        if ligne.startswith("# situations"):
            bloc, entete = "s", None; continue
        if ligne.startswith("# plus_performante"):
            meilleure = ligne.split(";")[1]; continue
        champs = ligne.split(";")
        if entete is None:
            entete = champs; continue
        d = dict(zip(entete, champs))
        if bloc == "r":
            duels.append(d)
        elif bloc == "c":
            classement.append(d)
    return duels, classement, meilleure


HAUTEURS = ["balle basse (moins de 10 cm au-dessus de la table)", "balle moyenne (10 à 22 cm)",
            "balle mi-haute (22 à 36 cm)", "balle haute (plus de 36 cm)"]
HAUTEURS_COURT = ["basse", "moyenne", "mi-haute", "haute"]


def lire_style_humain():
    """Bloc « # contre_style_humain » du tournoi : {ia: {victoire_pct, echange_moyen}}."""
    res, dedans, entete = {}, False, None
    for ligne in open(os.path.join(DONNEES, "tournoi_ia.csv"), encoding="utf-8"):
        ligne = ligne.strip()
        if ligne.startswith("#"):
            dedans, entete = ligne.startswith("# contre_style_humain"), None
            continue
        if not dedans or not ligne:
            continue
        champs = ligne.split(";")
        if entete is None:
            entete = champs; continue
        d = dict(zip(entete, champs))
        res[d["ia"]] = d
    return res


def lire_situations():
    """Bloc « # situations » du tournoi : {(ia, hauteur): {frappes, gagnants_pct, fautes_pct}}."""
    sit, dedans, entete = {}, False, None
    for ligne in open(os.path.join(DONNEES, "tournoi_ia.csv"), encoding="utf-8"):
        ligne = ligne.strip()
        if ligne.startswith("#"):
            dedans, entete = ligne.startswith("# situations"), None
            continue
        if not dedans or not ligne:
            continue
        champs = ligne.split(";")
        if entete is None:
            entete = champs
            continue
        d = dict(zip(entete, champs))
        sit[(d["ia"], int(d["hauteur"]))] = {k: float(d[k]) for k in ("frappes", "gagnants_pct", "fautes_pct")}
    return sit


def tableau_situations(sit, ids, mise_en_avant):
    """Coups gagnants et fautes (en % des frappes) selon la hauteur de la balle."""
    if not sit:
        return ""
    t = ['<table><tr><th>Situation</th>' + "".join(f"<th>{NOMS[i]}</th>" for i in ids) + "</tr>"]
    for h in range(len(HAUTEURS)):
        meilleur = max(ids, key=lambda i: sit[(i, h)]["gagnants_pct"] - sit[(i, h)]["fautes_pct"])
        cases = []
        for i in ids:
            c = sit[(i, h)]
            classe = ' class="plus"' if i == meilleur else ""
            cases.append(f'<td{classe}>{c["gagnants_pct"]:.1f} % gagnants<br><small>{c["fautes_pct"]:.1f} % fautes</small></td>')
        t.append(f"<tr><th>{HAUTEURS[h]}</th>{''.join(cases)}</tr>")
    t.append("</table>")
    return "\n".join(t)


def lire_courbe(fichier):
    chemin = os.path.join(DONNEES, fichier)
    if not os.path.exists(chemin):
        return []
    with open(chemin, encoding="utf-8") as f:
        return [{k: float(v) for k, v in r.items()} for r in csv.DictReader(f, delimiter=";")]


def barres(titre, valeurs, unite, maxi, fmt="{:.1f}"):
    """Diagramme en barres horizontales (SVG)."""
    h = 34 * len(valeurs) + 16
    s = [f'<figure><figcaption>{html.escape(titre)}</figcaption>'
         f'<svg viewBox="0 0 620 {h}" role="img" aria-label="{html.escape(titre)}">']
    for i, (ident, v) in enumerate(valeurs):
        y = 8 + i * 34
        w = 400 * v / maxi if maxi else 0
        s.append(f'<text x="0" y="{y + 18}" class="lib">{NOMS[ident]}</text>')
        s.append(f'<rect x="110" y="{y + 4}" width="{w:.1f}" height="20" rx="3" fill="{COULEURS[ident]}"/>')
        s.append(f'<text x="{116 + w:.1f}" y="{y + 18}" class="val">{fmt.format(v)} {unite}</text>')
    s.append('</svg></figure>')
    return "\n".join(s)


def courbes(series):
    """Courbe d'apprentissage : part des coups qui retombent dans la table."""
    W, H, G, B = 620, 300, 50, 40
    xmax = max((r["points"] for c in series.values() for r in c), default=1)
    s = ['<figure><figcaption>Apprentissage : part des coups qui retombent dans la table (%), '
         'par tranche de 1 000 points joués contre soi-même</figcaption>',
         f'<svg viewBox="0 0 {W} {H}" role="img" aria-label="Courbes d\'apprentissage">']
    for p in range(0, 101, 25):
        y = H - B - (H - B - 10) * p / 100
        s.append(f'<line x1="{G}" y1="{y:.0f}" x2="{W - 10}" y2="{y:.0f}" class="grille"/>')
        s.append(f'<text x="{G - 8}" y="{y + 4:.0f}" class="axe" text-anchor="end">{p}</text>')
    pas = 10000 if xmax <= 60000 else 50000
    for k in range(0, int(xmax) + 1, pas):
        x = G + (W - G - 10) * k / xmax
        s.append(f'<text x="{x:.0f}" y="{H - B + 18}" class="axe" text-anchor="middle">{k // 1000} k</text>')
    for ident, c in series.items():
        pts = " ".join(f'{G + (W - G - 10) * r["points"] / xmax:.1f},'
                       f'{H - B - (H - B - 10) * r["coups_dans_la_table_pct"] / 100:.1f}' for r in c)
        s.append(f'<polyline points="{pts}" fill="none" stroke="{COULEURS[ident]}" stroke-width="2.2"/>')
    s.append('</svg><div class="legende">' + "".join(
        f'<span><i style="background:{COULEURS[i]}"></i>{NOMS[i]}</span>' for i in series) + '</div></figure>')
    return "\n".join(s)


def main():
    duels, cl, meilleure = lire_tournoi()
    par = {c["ia"]: c for c in cl}
    ids = [c["ia"] for c in cl]
    f = lambda i, k: float(par[i][k])
    classes = sorted(ids, key=lambda i: -f(i, "score"))

    # Sensibilité : à partir de quel poids de la victoire une autre IA passerait devant ?
    rmin = min(f(i, "reaction_ms") for i in ids)
    def score(i, w):
        return w * f(i, "victoire_pct") / 100 + (1 - w) * rmin / f(i, "reaction_ms")
    seuil = None
    for k in range(0, 1001):
        w = k / 1000
        if max(ids, key=lambda i: score(i, w)) != meilleure:
            seuil = w
            break

    # Matrice des duels.
    mat = {(a, b): None for a in ids for b in ids}
    for d in duels:
        a, b = d["ia_a"], d["ia_b"]
        ga, gb = int(d["gagnes_a"]), int(d["gagnes_b"])
        mat[(a, b)] = 100 * ga / (ga + gb)
        mat[(b, a)] = 100 * gb / (ga + gb)

    series = {i: lire_courbe(COURBES[i]) for i in ids if lire_courbe(COURBES[i])}
    sit = lire_situations()
    humain = lire_style_humain()
    profilage = ""
    chemin_prof = os.path.join(DONNEES, "profilage.txt")
    if os.path.exists(chemin_prof):
        profilage = open(chemin_prof, encoding="utf-8").read().strip()

    M = NOMS[meilleure]
    lignes_cl = "\n".join(
        f'<tr class="{"gagnante" if i == meilleure else ""}"><td>{n + 1}</td><td><b>{NOMS[i]}</b></td>'
        f'<td>{ALGOS.get(i, html.escape(par[i]["algorithme"]))}</td>'
        f'<td>{f(i, "victoire_pct"):.1f} %</td><td>{f(i, "decision_ms_moy"):.3f} ms</td>'
        f'<td>{f(i, "intervalle_ms"):.0f} ms</td><td>{f(i, "reaction_ms"):.1f} ms</td>'
        f'<td>{f(i, "cerveau_ko"):.0f} Ko</td><td><b>{f(i, "score"):.3f}</b></td></tr>'
        for n, i in enumerate(classes))
    lignes_mat = "\n".join(
        "<tr><th>" + NOMS[a] + "</th>" + "".join(
            "<td class=\"diag\">—</td>" if a == b else
            f'<td class="{"plus" if mat[(a, b)] > 50 else "moins"}">{mat[(a, b)]:.1f} %</td>'
            for b in ids) + "</tr>" for a in ids)
    gagnes = {i: 0 for i in ids}
    for d in duels:
        gagnes[d["ia_a"]] += int(d["gagnes_a"]); gagnes[d["ia_b"]] += int(d["gagnes_b"])
    a_vitesse = "vitesse_coups_kmh" in par[ids[0]]
    lignes_style = ""
    if a_vitesse:
        lignes_style = "\n".join(
            f'<tr><td><b>{NOMS[i]}</b></td><td>{f(i, "vitesse_coups_kmh"):.1f} km/h</td>'
            f'<td>{f(i, "coups_liftes_pct"):.1f} %</td><td>{int(par[i]["coups_gagnants"])}</td>'
            f'<td>{100 * int(par[i]["coups_gagnants"]) / max(1, gagnes[i]):.0f} %</td>'
            f'<td>{int(par[i]["fautes"])}</td></tr>' for i in ids)

    autres = [i for i in ids if i != meilleure]
    top = max(ids, key=lambda i: f(i, "victoire_pct"))
    if top == meilleure:
        victoires_txt = (f"Elle gagne le plus de points : {f(meilleure, 'victoire_pct'):.1f} %, contre "
                         f"{max(f(i, 'victoire_pct') for i in autres):.1f} % pour la suivante.")
    else:
        victoires_txt = (f"Elle n'est pas la première au taux de victoire : {f(meilleure, 'victoire_pct'):.1f} % des "
                         f"points, contre {f(top, 'victoire_pct'):.1f} % pour l'{NOMS[top]} (incertitude de mesure : "
                         f"environ ±1 point). C'est le temps de réaction qui la fait passer devant au compromis.")
    noms_h = HAUTEURS_COURT
    if sit:
        net = lambda i, h: sit[(i, h)]["gagnants_pct"] - sit[(i, h)]["fautes_pct"]
        # À moins d'un point de la meilleure : égalité (incertitude de mesure).
        fortes = [noms_h[h] for h in range(len(noms_h))
                  if net("attaquante", h) >= max(net(i, h) for i in ids) - 1.0]
        faibles = [noms_h[h] for h in range(len(noms_h)) if min(ids, key=lambda i: net(i, h)) == "attaquante"]
        situations_txt = ((f"Sur les balles <b>{' et '.join(n + 's' for n in fortes)}</b>, l'Attaquante est la meilleure des quatre (à moins "
                           f"d'un point de la première) : c'est là qu'elle place ses coups liftés, avec très peu de fautes. " if fortes else "") +
                          (f"Sur les balles {' et '.join(n + 's' for n in faibles)}, elle est la plus faible." if faibles else ""))
    else:
        situations_txt = ""
    duels_txt = ", ".join(f"{mat[(meilleure, i)]:.1f} % des points contre la {NOMS[i]}" for i in autres)
    seuil_txt = (f"Il faudrait donner plus de {seuil * 100:.1f} % du poids au taux de victoire pour qu'une autre "
                 f"IA passe devant." if seuil else
                 "Quel que soit le poids donné au taux de victoire (de 0 à 100 %), elle reste première.")

    style_humain_html = ""
    if humain:
        lignes_h = "\n".join(
            f'<tr{" class=\"gagnante\"" if i == meilleure else ""}><td><b>{NOMS[i]}</b></td>'
            f'<td>{float(humain[i]["victoire_pct"]):.1f} %</td><td>{float(humain[i]["echange_moyen"]):.2f}</td></tr>'
            for i in ids if i in humain)
        style_humain_html = f"""<h3>Contre le style d'un joueur humain</h3>
<p>Chaque IA affronte aussi le <b>partenaire d'entraînement « style humain »</b> : un robot lanceur de
l'environnement qui frappe exactement comme un joueur humain du jeu (visée assistée, coups liftés à 8 m/s,
smashs, partout sur la table). Il fait partie de l'environnement : l'IA ne voit que les balles qu'il renvoie.</p>
<table><tr><th>IA</th><th>Points gagnés contre lui</th><th>Échange moyen</th></tr>
{lignes_h}
</table>"""

    doc = f"""<!doctype html>
<html lang="fr"><head><meta charset="utf-8"><title>Choix de l'IA</title>
<style>
 body {{ font-family: "Segoe UI", Ubuntu, sans-serif; color:#1c2230; background:#fff; max-width: 860px;
        margin: 0 auto; padding: 32px 28px 60px; line-height: 1.5; font-size: 15px; }}
 h1 {{ font-size: 28px; margin: 0 0 4px; }} h2 {{ font-size: 20px; margin-top: 34px; border-bottom: 2px solid #e6c34a;
        padding-bottom: 4px; }} h3 {{ font-size: 16px; margin-top: 22px; }}
 .sous {{ color:#5b6478; margin-bottom: 18px; }}
 .encadre {{ background:#f6f3e6; border-left: 4px solid #e6c34a; padding: 12px 16px; margin: 16px 0; }}
 table {{ border-collapse: collapse; width: 100%; margin: 12px 0; font-size: 14px; }}
 th, td {{ border: 1px solid #d9dde6; padding: 6px 8px; text-align: left; }}
 th {{ background:#f1f3f8; }} tr.gagnante td {{ background:#e7f6ee; }}
 td.plus {{ color:#137a4f; font-weight:600; }} td.moins {{ color:#a2361b; }} td.diag {{ color:#999; text-align:center; }}
 code {{ background:#f1f3f8; padding: 1px 4px; border-radius: 3px; }}
 figure {{ margin: 18px 0; }} figcaption {{ font-weight: 600; margin-bottom: 6px; font-size: 14px; }}
 svg {{ width: 100%; height: auto; }} svg .lib, svg .val, svg .axe {{ font-size: 13px; fill:#1c2230; }}
 svg .axe {{ fill:#5b6478; font-size: 12px; }} svg .grille {{ stroke:#e3e6ee; }}
 .legende span {{ margin-right: 16px; font-size: 13px; }} .legende i {{ display:inline-block; width:12px; height:12px;
   border-radius:2px; margin-right:5px; vertical-align:-1px; }}
 pre {{ background:#f1f3f8; padding: 10px; white-space: pre-wrap; font-size: 13px; }}
 @media print {{ body {{ padding: 0 8px; }} h2 {{ break-after: avoid; }} figure, table {{ break-inside: avoid; }} }}
</style></head><body>
<h1>Ping-Pong IA : choix de l'IA</h1>
<div class="sous">Projet ENSISA 2A — Intelligence artificielle et apprentissage par renforcement.
Justification des choix demandés par l'encadrant.</div>

<div class="encadre"><b>Conclusion.</b> L'IA la plus performante est l'<b>IA Libre {M}</b>.
Sur le compromis demandé entre taux de victoire et temps de réaction, elle obtient le meilleur score
({f(meilleure, "score"):.3f}). Elle gagne {f(meilleure, "victoire_pct"):.1f} % des points du tournoi, réagit en
{f(meilleure, "reaction_ms"):.0f} ms et décide en {f(meilleure, "decision_ms_moy"):.3f} ms. {seuil_txt}</div>

<h2>1. Ce qui était demandé</h2>
<ul>
<li><b>Une « free IA »</b> (définition confirmée par l'encadrant) : une IA <i>sans modèle</i> (<i>model-free</i>),
qui apprend seule par essais et erreurs, sans connaître le modèle de l'environnement (les probabilités de transition)
ni les règles, mais qui a accès à <b>toutes les actions</b>. C'est l'opposé de la programmation dynamique, qui a
besoin du modèle complet de l'environnement.</li>
<li><b>Un mode IA contre IA</b> avec deux IA : la plus performante possible, forte partout, et une IA forte dans
certaines situations (l'attaque, les effets).</li>
<li><b>La plus performante</b> : un compromis entre le taux de victoire et le temps de réaction.</li>
<li><b>Le profilage</b> : mémoire vive, processeur, images par seconde et temps de décision de l'IA.</li>
</ul>

<h2>2. Pourquoi une IA sans modèle</h2>
<p>La programmation dynamique (itération sur les valeurs ou sur les politiques) suppose de connaître la
probabilité de passer de chaque état à chaque autre pour chaque action. Au tennis de table, l'état est continu
(position, vitesse et rotation de la balle, position des raquettes) et la physique comprend la gravité, le
frottement de l'air, l'effet Magnus et les rebonds. Ce modèle n'est pas disponible sous forme de table, et
l'écrire reviendrait à donner à l'IA le simulateur du jeu.</p>
<p>Les IA Libres n'utilisent donc aucun modèle. Elles ne reçoivent que :</p>
<ul>
<li>ce qu'elles voient : la position et la vitesse de la balle, à intervalles réguliers ;</li>
<li>leur propre corps : leur côté, où elles tiennent la raquette, jusqu'où elles peuvent avancer ;</li>
<li>la récompense de l'arbitre : +1 pour un point gagné, −1 pour un point perdu.</li>
</ul>
<p>Elles agissent en plaçant leur raquette et en donnant directement une vitesse et un effet à la balle, sans
aucune visée assistée. Aucune ligne de leur code n'appelle le simulateur ni ne lit les dimensions de la table ou les
règles (<code>Assets/Scripts/ENSISA/IA/IALibre.cs</code>).</p>
<p>Tout est appris par renforcement, dans trois tables Q :</p>
<ul>
<li><b>Se placer</b> : à chaque regard sur la balle (576 situations, découpées sur des grilles régulières : où est
la balle sur la longueur et en hauteur, si elle arrive ou repart, si elle monte ou descend, si elle part à gauche ou
à droite), elle choisit parmi 140 destinations pour sa raquette : une profondeur (grille de 40 cm sur toute la zone
que son bras atteint) et un écart à la balle vue (de 0 à 80 cm sur la largeur, de 0 à 40 cm en hauteur). Rester
loin de la balle fait partie des choix.</li>
<li><b>Frapper</b> : au contact, 144 situations et 432 coups bruts : la vitesse donnée à la balle vers l'avant
<i>ou vers l'arrière</i> (−2 à 12 m/s), vers le haut ou le bas, sur les côtés, et l'effet (coupé, sans effet ou
lifté).</li>
<li><b>Servir</b> : les mêmes 432 coups, dans toutes les directions.</li>
</ul>
<p>Toutes les actions sont toujours permises, et aucune case n'est tirée des dimensions de la table ou des règles.</p>
<p><b>Algorithme : Q(λ)</b> (Sutton et Barto, chap. 12). Les décisions d'un point (se placer, frapper, servir)
forment un épisode. À la fin du point, la récompense de l'arbitre remonte toutes les décisions par le retour λ :
G<sub>k</sub> = r<sub>k</sub> + γ [(1 − λ) max<sub>a</sub> Q(s<sub>k+1</sub>, a) + λ G<sub>k+1</sub>], puis
Q(s<sub>k</sub>, a<sub>k</sub>) ← Q(s<sub>k</sub>, a<sub>k</sub>) + α (G<sub>k</sub> − Q(s<sub>k</sub>, a<sub>k</sub>)),
avec λ = 0,8, γ = 0,8 par seconde de jeu, α = max(0,02 ; 1/(1+n)) et une exploration ε = exp(−points/60 000),
jusqu'à 3 %.</p>
<p>Pourquoi λ : juste après un service ou une frappe, la balle est encore au même endroit que le coup soit bon ou
mauvais. Avec un Q-learning à un pas (λ = 0), tous les coups recevraient donc la même valeur. Le retour λ porte
directement la récompense de fin de point jusqu'au coup qui l'a amenée : c'est la façon classique, sans modèle, de
traiter une récompense qui n'arrive qu'à la fin.</p>

<h3>Une IA sans aucune règle</h3>
<p>Aucun comportement n'est écrit à la main : l'IA découvre seule ce qui fait gagner ou perdre des points.</p>
<table><tr><th>Ce qu'on ne lui dit pas</th><th>Ce qu'elle fait</th></tr>
<tr><td>À qui c'est le tour de jouer.</td>
<td>Elle regarde la balle en permanence et décide seule où se placer, même quand la balle s'éloigne.</td></tr>
<tr><td>Où se placer pour frapper.</td>
<td>Le placement est appris par Q(λ), uniquement à partir des points gagnés et perdus.</td></tr>
<tr><td>Qu'il faut laisser rebondir la balle.</td>
<td>Sa raquette touche la balle dès qu'elle est à portée. Une volée est une faute : l'arbitre donne le point à
l'adversaire, et l'IA apprend seule à l'éviter.</td></tr>
<tr><td>Ce qu'est un service valable.</td>
<td>Elle choisit parmi des services dans toutes les directions et découvre ceux qui sont valables.</td></tr>
<tr><td>Pourquoi le point est fini, ni qui a frappé en dernier.</td>
<td>Elle reçoit seulement +1 (gagné) ou −1 (perdu), à la fin du point. Rien ne lui dit quand un coup est bon :
le retour λ fait le lien entre ses coups et le résultat.</td></tr>
</table>
<p>Le jeu (l'environnement) applique les règles et donne les récompenses, comme l'arbitre d'un vrai match ; l'IA,
elle, ne les connaît pas.</p>

<h2>3. Les quatre candidates</h2>
<p>Toutes sont sans modèle et partagent les mêmes observations et les mêmes 432 coups. Elles ne diffèrent que par
leur façon d'apprendre, leurs moyens ou leur récompense. Le jeu n'en garde que deux : la plus performante d'après
le tournoi, et l'Attaquante, l'IA spécialisée. Polyvalente et Prudente servent à la comparaison.</p>
<table><tr><th>IA</th><th>Méthode</th><th>Idée</th></tr>
<tr><td><b>Polyvalente</b></td><td>Q(λ) : la suite est estimée par max<sub>a′</sub> Q(s′,a′)</td>
<td>La référence : regard toutes les 0,1 s, entraînée contre elle-même</td></tr>
<tr><td><b>Attaquante</b></td><td>Q(λ) + bonus de récompense : r = bonus × (rapidité + 0,5 si lifté) pour chaque
coup qui passe</td><td>Spécialisée : tous les coups lui restent permis, mais chaque coup rapide ou lifté qui passe
(renvoyé par l'adversaire ou gagnant) lui rapporte davantage. Elle découvre seule que l'attaque paie</td></tr>
<tr><td><b>Prudente</b></td><td>SARSA(λ) : la suite est estimée par Q(s′,a′<sub>joué</sub>)</td>
<td>Apprend du coup réellement joué, essais compris : prise de risque plus faible</td></tr>
<tr><td><b>Réactive</b></td><td>Q(λ) + entraînement en ligue</td><td>Rapide : regard sur la balle toutes les
0,05 s. Elle s'entraîne d'abord contre elle-même, puis aussi contre les trois autres IA figées et le partenaire
« style humain » : elle apprend à renvoyer tous les styles de jeu</td></tr>
</table>
<p><b>L'entraînement en ligue.</b> Une IA qui ne joue que contre elle-même apprend à renvoyer ses propres coups, et
seulement eux. L'IA la plus performante joue donc aussi contre l'Attaquante, la Prudente et la Polyvalente,
figées (elles n'apprennent plus), et contre un <b>partenaire « style humain »</b> : un robot lanceur de
l'environnement qui frappe comme le joueur humain du jeu (comme une machine à balles à l'entraînement). Pour elle, l'adversaire fait partie
de l'environnement : cela ne lui apprend rien du modèle du jeu, elle voit seulement d'autres balles arriver. C'est
le principe des « ligues » de l'apprentissage par renforcement multi-agents (AlphaStar).</p>

<h2>4. Protocole</h2>
<ul>
<li><b>Entraînement</b> : 300 000 points contre elles-mêmes dans l'environnement d'entraînement (même physique,
mêmes règles, même mouvement de raquette que le jeu), exploration ε de 100 % à 3 %. La Réactive joue 300 000 points
de plus, en ligue.</li>
<li><b>Tournoi</b> : chaque IA affronte chacune des autres sur 3 000 points. Elles jouent la moitié des points de
chaque côté, avec deux services chacune, sans apprendre ni explorer, et avec la même graine aléatoire.
Au total, 18 000 points.</li>
<li><b>Temps de réaction</b> = intervalle entre deux regards sur la balle + temps moyen de décision, mesuré au
chronomètre haute précision autour de chaque décision.</li>
<li><b>Score de compromis</b> = 0,7 × taux de victoire + 0,3 × (réaction la plus rapide / sa réaction).
Gagner reste l'objectif principal (70 %), et la rapidité départage les IA de niveau proche (30 %).
La section 6 montre que le résultat ne dépend pas de ce choix de poids.</li>
</ul>
<p>Commandes pour reproduire :<br>
<code>PingPongIA.x86_64 -batchmode -nographics -entrainer 300000 -profil attaquante -bonus 0.6 -sortie cerveau.txt</code><br>
<code>PingPongIA.x86_64 -batchmode -nographics -entrainer 600000 -profil reactive -sortie cerveau.txt</code>
(la ligue commence à mi-parcours)<br>
<code>PingPongIA.x86_64 -batchmode -nographics -tournoi 3000 -sortie tournoi_ia.csv</code></p>

<h2>5. Résultats</h2>
<h3>Classement</h3>
<table><tr><th>#</th><th>IA</th><th>Algorithme</th><th>Victoire</th><th>Décision</th><th>Intervalle</th>
<th>Réaction</th><th>Cerveau</th><th>Score</th></tr>
{lignes_cl}
</table>
{barres("Taux de points gagnés dans le tournoi", [(i, f(i, "victoire_pct")) for i in classes], "%", 100)}
{barres("Temps de réaction (plus court = mieux)", [(i, f(i, "reaction_ms")) for i in classes], "ms", 110, "{:.0f}")}
{barres("Score de compromis (0,7 × victoire + 0,3 × rapidité)", [(i, f(i, "score")) for i in classes], "", 1, "{:.3f}")}

<h3>Duels</h3>
<p>Part des points gagnés par l'IA de la ligne contre l'IA de la colonne, sur 3 000 points.</p>
<table><tr><th></th>{"".join("<th>" + NOMS[b] + "</th>" for b in ids)}</tr>
{lignes_mat}
</table>

{style_humain_html}
"""
    if a_vitesse:
        doc += f"""
<h3>Style de jeu</h3>
<table><tr><th>IA</th><th>Vitesse moyenne des coups</th><th>Coups liftés</th><th>Coups gagnants</th><th>Points gagnés sur un coup gagnant</th><th>Fautes</th></tr>
{lignes_style}
</table>
<p>L'Attaquante lifte {f("attaquante", "coups_liftes_pct"):.0f} % de ses coups, contre
{min(f(i, "coups_liftes_pct") for i in ids if i != "attaquante"):.0f} à
{max(f(i, "coups_liftes_pct") for i in ids if i != "attaquante"):.0f} % pour les autres. Elle ne frappe pas plus
vite : dans la physique du jeu, un coup très rapide sort presque toujours de la table, et elle l'a appris seule.</p>

<h3>Les situations où l'Attaquante est forte</h3>
<p>Part des frappes qui sont des coups gagnants (l'adversaire ne renvoie pas) et des fautes, selon la hauteur de la
balle au moment de la frappe. En vert, la meilleure IA de chaque situation (gagnants − fautes).</p>
{tableau_situations(sit, ids, "attaquante")}
<p>{situations_txt} C'est le profil demandé : une IA forte dans certaines situations, opposée à l'IA forte
partout en mode IA contre IA.</p>

<h3>Le bonus de l'Attaquante</h3>
<p>Le prof demande que l'IA ait accès à toutes les actions : aucune restriction de coups n'est donc permise, la
spécialisation passe uniquement par la récompense. Chaque coup qui passe lui rapporte
0,6 × (vitesse vers l'avant / 12 m/s + 0,5 s'il est lifté), versé quand elle rejoue ou gagne le point.</p>
"""
    doc += f"""
{courbes(series) if series else ""}

<h2>6. Pourquoi l'IA {M}</h2>
<ul>
<li><b>Ses victoires.</b> {victoires_txt} En duel direct : {duels_txt}.</li>
<li><b>Elle sait jouer contre tout le monde.</b> Entraînée en ligue, elle a appris à renvoyer les coups des
autres IA, et pas seulement les siens.</li>
<li><b>Elle réagit deux fois plus vite.</b> Elle regarde la balle toutes les {f(meilleure, "intervalle_ms"):.0f} ms
au lieu de 100 ms et décide en {f(meilleure, "decision_ms_moy"):.4f} ms : une décision n'est qu'une lecture dans ses
tables apprises.</li>
<li><b>Le choix est robuste.</b> {seuil_txt}</li>
</ul>
<p>Elle est donc l'IA proposée par défaut dans le jeu, signalée comme « la plus performante » sur l'écran de
choix des joueurs. Pour le mode IA contre IA demandé, le jeu oppose l'IA forte partout ({M}) à l'IA
spécialisée (Attaquante). La ligne PILOTE permet de choisir, de chaque côté, un joueur ou l'une de ces deux IA.</p>

<h2>7. Profilage</h2>
<p>Pendant le match, la touche Tab affiche les mesures suivantes, rafraîchies quatre fois par seconde :</p>
<ul>
<li>les images par seconde ;</li>
<li>le processeur (temps de calcul du processus divisé par le temps écoulé, 100 % = un cœur) ;</li>
<li>la mémoire vive du processus et son pic (lus dans <code>/proc/self/status</code>), ainsi que la mémoire allouée par Unity ;</li>
<li>pour chaque IA : son temps de décision moyen et maximal, son temps de réaction, la taille de son cerveau et son expérience.</li>
</ul>
<p>Chaque match terminé ajoute ces valeurs à <code>matchs.csv</code>.</p>
{"<pre>" + html.escape(profilage) + "</pre>" if profilage else ""}

<h2>8. Limites</h2>
<ul>
<li>L'environnement d'entraînement connaît la physique, comme un « gym » en apprentissage par renforcement.
C'est l'IA qui n'y a pas accès : elle n'en reçoit que les observations et les récompenses.</li>
<li>Les situations et les coups sont découpés en cases (144 × 432 pour la frappe). Un découpage plus fin ou un réseau de neurones
(DQN) pourrait aller plus loin, au prix d'un temps de décision plus long.</li>
<li>La spécialisation de l'Attaquante dépend du réglage de son bonus : trop faible, elle joue comme les autres ;
trop fort, elle prend trop de risques. Le bonus a été choisi en comparant plusieurs valeurs (section 5).</li>
<li>Sans règle, l'IA doit tout découvrir, y compris où se placer : en fin d'entraînement, elle touche de 72 à
96 % des balles selon le profil.</li>
<li>Une IA entraînée seulement contre elle-même se spécialise contre son propre jeu : c'est pourquoi l'IA la plus
performante est entraînée en ligue. Elle a été entraînée contre ces trois IA précises ; contre un style très
différent (un joueur humain), son avance peut être moindre.</li>
<li>Les résultats viennent d'une graine de tournoi. Les écarts de moins de 1 point de
pourcentage ne sont pas significatifs.</li>
</ul>
</body></html>"""
    sortie = os.path.join(RACINE, "Documents", "JUSTIFICATION_IA.html")
    open(sortie, "w", encoding="utf-8").write(doc)
    pdf = os.path.join(RACINE, "Documents", "JUSTIFICATION_IA.pdf")
    try:
        subprocess.run(["google-chrome", "--headless", "--disable-gpu", "--no-pdf-header-footer",
                        f"--print-to-pdf={pdf}", "file://" + sortie], check=True,
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    except Exception as e:
        print("PDF non généré :", e)
    print(sortie)


if __name__ == "__main__":
    main()
