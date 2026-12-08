'use strict';
/* « Ton PC » (verdict par point), recherche du jeu avec progression, « Fichiers complets ? ».
   Chargé après installation.js. Les textes viennent du programme (déjà dans la bonne langue) ;
   les libellés écrits ici sont dans le dictionnaire de en.js. */

S.pcv = { res: null, charge: false, erreur: null, pour: null };   // vérification du PC
S.jv = { chemin: null, res: null, charge: false };                // fichiers du jeu
S.rech = null;                                                    // recherche du jeu en cours

/* ===================== verdicts : icône + mot, jamais la couleur seule ===================== */
const ICONES_VERDICT = {
  ok: '<circle cx="12" cy="12" r="9"/><path d="M8 12.5l2.8 2.8L16 9.5"/>',
  limite: '<path d="M12 4.5l9 15.5H3z"/><path d="M12 10v4.2M12 17.2h.01"/>',
  insuffisant: '<circle cx="12" cy="12" r="9"/><path d="M9 9l6 6M15 9l-6 6"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>',
};
const MOT_VERDICT = { ok: 'OK', limite: 'Limite', insuffisant: 'Insuffisant', info: 'Info' };
const icVerdict = (v, t = 16) =>
  `<svg class="vi vi-${v}" width="${t}" height="${t}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONES_VERDICT[v] || ICONES_VERDICT.info}</svg>`;
const pastilleVerdict = v => `<span class="verdict-pc">${icVerdict(v)}<span>${MOT_VERDICT[v] || ''}</span></span>`;
const tailleGo = o => `${nf1.format(o / 1073741824)} ${Langue.code === 'en' ? 'GB' : 'Go'}`;
const dateCourte = iso => new Date(iso).toLocaleDateString(LOCALE, { day: 'numeric', month: 'short', year: 'numeric' });
const rendreSiVisible = () => { if (S.onglet === 'runners' || (typeof besoinBienvenue === 'function' && besoinBienvenue())) rendre(); };

/* ===================== Ton PC ===================== */
async function verifierPC(forcer = false) {
  if (S.pcv.charge) return;
  S.pcv.charge = true;
  S.pcv.erreur = null;
  S.pcv.pour = S.init?.dossierJeu || '';
  if (forcer) rendreSiVisible();
  try { S.pcv.res = await rpc('pc.verifier', { forcer }); }
  catch (e) { S.pcv.erreur = e.message || 'Erreur'; }
  S.pcv.charge = false;
  rendreSiVisible();
}

// Lance la mesure la première fois qu'un écran en a besoin (ou si le dossier du jeu a changé).
function declencherVerifPC() {
  const p = S.pcv;
  if (p.charge || p.erreur) return;
  if (!p.res || p.pour !== (S.init?.dossierJeu || '')) setTimeout(() => verifierPC(false), 0);
}

const aSurveiller = p => p.verdict === 'limite' || p.verdict === 'insuffisant';

function ligneVerif(p) {
  return `<div class="verif-ligne">${pastilleVerdict(p.verdict)}<div class="cible">
    <span class="t">${esc(p.titre)}</span><span class="val num">${esc(p.valeur)}</span>${p.detail ? `<span class="det">${esc(p.detail)}</span>` : ''}</div></div>`;
}

function grilleVerif(points) {
  let g = null;
  return points.map(p => {
    const tete = p.groupe !== g ? `<div class="verif-groupe">${esc(p.groupe)}</div>` : '';
    g = p.groupe;
    return tete + ligneVerif(p);
  }).join('');
}

function conseilVerif(c) {
  if (!c) return '';
  return `<div class="verif-conseil"><div class="titre-section">Conseil pour ce PC</div>
    <div class="l"><b>Build du runner</b><span>${esc(c.texteBuild)}</span></div>
    ${c.texteProfil ? `<div class="l"><b>Profil de réglages</b><span>${esc(c.texteProfil)}</span></div>` : ''}
    ${(c.notes || []).map(n => `<div class="l"><b></b><span>${esc(n)}</span></div>`).join('')}</div>`;
}

// Section complète (onglet Runners).
function blocVerifPC() {
  declencherVerifPC();
  const r = S.pcv.res;
  let corps;
  if (!r) corps = S.pcv.erreur
    ? `<div class="verif-resume">${icVerdict('limite', 20)}<strong>Impossible de vérifier ce PC.</strong><button class="btn discret petit" data-a="reverifierPC" data-k="vpc-r">Réessayer</button></div>`
    : `<p class="aide">Vérification en cours…</p>`;
  else corps = `<div class="verif-resume">${icVerdict(r.global, 20)}<strong>${esc(r.resume)}</strong>
      <button class="btn discret petit" data-a="reverifierPC" data-k="vpc-r" ${S.pcv.charge ? 'disabled' : ''}>${ic('rafraichir', 14)}Revérifier</button></div>
    <div class="verif-grille">${grilleVerif(r.points)}</div>${conseilVerif(r.recommandation)}`;
  return `<div class="pc verif-pc"><div class="titre-section">Ton PC</div>${corps}</div>`;
}

// Résumé court : seulement les points à surveiller, le conseil, et tout le détail dans un « Tout voir ».
function blocVerifPCCompact() {
  declencherVerifPC();
  const r = S.pcv.res;
  if (!r) return S.pcv.erreur ? '' : `<div class="verif-compact"><p class="aide">Vérification de ton PC…</p></div>`;
  const c = r.recommandation;
  return `<div class="verif-compact">
    <div class="verif-resume">${icVerdict(r.global, 20)}<strong>${esc(r.resume)}</strong></div>
    ${r.points.filter(aSurveiller).map(ligneVerif).join('')}
    ${c ? `<div class="verif-conseil"><div class="l"><b>Build du runner</b><span>${esc(c.texteBuild)}</span></div>
      ${c.texteProfil ? `<div class="l"><b>Profil de réglages</b><span>${esc(c.texteProfil)}</span></div>` : ''}</div>` : ''}
    <details class="verif-tout"><summary>Tout voir</summary><div class="verif-grille">${grilleVerif(r.points)}</div>${conseilVerif(c)}</details>
  </div>`;
}

// Pour le formulaire d'installation d'un runner : attend la mesure (déjà en cache la plupart du temps).
async function resumePCFormulaire() {
  if (!S.pcv.res && !S.pcv.erreur && !S.pcv.charge) {
    S.pcv.charge = true;
    S.pcv.pour = S.init?.dossierJeu || '';
    try { S.pcv.res = await rpc('pc.verifier', { forcer: false }); } catch (e) { S.pcv.erreur = e.message || 'Erreur'; }
    S.pcv.charge = false;
  }
  return S.pcv.res ? blocVerifPCCompact() : '';
}

/* ===================== Fichiers complets ? ===================== */
function assurerVerifJeu(forcer = false) {
  const d = S.init?.dossierJeu;
  if (!d) { S.jv = { chemin: null, res: null, charge: false }; return; }
  if (!forcer && S.jv.chemin === d) return;
  S.jv = { chemin: d, res: null, charge: true };
  rpc('jeu.verifierFichiers', { dossier: d })
    .then(r => { if (S.jv.chemin === d) { S.jv.res = r; S.jv.charge = false; rendreSiVisible(); } })
    .catch(e => { if (S.jv.chemin === d) { S.jv.res = { erreur: e.message || 'Erreur' }; S.jv.charge = false; rendreSiVisible(); } });
}

function detailFichiersJeu() {
  if (!S.init?.dossierJeu) return '';
  assurerVerifJeu();
  const j = S.jv;
  if (!j.res) return `<div class="verif-fichiers"><div class="verif-sommaire">${icVerdict('info')}<strong>Fichiers complets ?</strong><span class="sous">Vérification en cours…</span></div></div>`;
  if (j.res.erreur) return `<div class="verif-fichiers"><div class="verif-sommaire">${icVerdict('limite')}<strong>Fichiers complets ?</strong><span class="sous">Impossible de vérifier ce dossier.</span>
    <button class="lien" data-a="reverifierFichiers" data-k="vf-r">Réessayer</button></div></div>`;
  const r = j.res;
  return `<details class="verif-fichiers" ${r.verdict === 'ok' ? '' : 'open'}>
    <summary class="verif-sommaire">${icVerdict(r.verdict)}<strong>Fichiers complets ?</strong><span>${esc(r.titre)}</span>
      <span class="sous num">${tailleGo(r.tailleOctets)} · <span>${nf0.format(r.nbFichiers)}</span> <span>fichiers</span></span></summary>
    <ul class="verif-liste">${r.controles.map(c => `<li>${icVerdict(c.verdict, 14)}<span class="lib">${esc(c.libelle)}</span>${c.detail ? `<span class="det">${esc(c.detail)}</span>` : ''}</li>`).join('')}</ul>
    <button class="lien" data-a="reverifierFichiers" data-k="vf-r">Revérifier</button>
  </details>`;
}

/* ===================== recherche du jeu ===================== */
const PHASES = {
  connus: 'Endroits connus (choix précédents, runners, autres launchers)',
  habituels: 'Dossiers habituels (Games, Téléchargements, Bureau, Documents)',
  disques: 'Parcours des disques',
};

function fenetreRecherche() {
  fermerCouche();
  const c = $('#couche');
  c.innerHTML = `<div class="voile"><div class="dialogue rech-jeu" role="dialog" aria-modal="true" aria-label="Recherche du jeu">
    <h2>Recherche du jeu</h2><p class="etape-ins"></p>
    <div class="progression"><div class="piste"><div class="rempli indetermine"></div></div></div>
    <p class="chiffres-ins aide"></p>
    <div class="trouves"></div>
    <div class="boutons"><button class="btn discret" data-rech="arreter">Arrêter</button></div></div></div>`;
  surFermeture = () => { if (S.rech) rpc('jeu.annulerRecherche').catch(() => { }); };
  $('.dialogue.rech-jeu', c).addEventListener('click', e => {
    const b = e.target.closest('[data-rech]');
    if (!b || !S.rech) return;
    if (b.dataset.rech === 'choisir') S.rech.choix = S.rech.trouves[+b.dataset.i]?.chemin || null;
    rpc('jeu.annulerRecherche').catch(() => { });
    b.disabled = true;
  });
  majFenetreRecherche();
}

function majFenetreRecherche() {
  const d = $('#couche .dialogue.rech-jeu');
  if (!d || !S.rech) return;
  const r = S.rech;
  $('.etape-ins', d).textContent = PHASES[r.phase] || '…';
  $('.chiffres-ins', d).innerHTML = `<span class="num">${nf0.format(r.dossiers || 0)}</span> <span>dossiers parcourus</span>${r.lecteur ? ` <span class="num">· ${esc(r.lecteur)}</span>` : ''}`;
  const t = r.trouves || [];
  const zone = $('.trouves', d);
  const cle = t.map(x => x.chemin).join('|');
  if (zone.dataset.cle === cle) return;
  zone.dataset.cle = cle;
  zone.innerHTML = t.length ? `<p class="aide">Trouvé. La recherche continue quelques secondes pour repérer d'autres copies.</p>
    ${t.map((x, i) => `<div class="trouve"><div style="min-width:0"><div class="chemin-trouve">${esc(x.chemin)}</div><div class="sous">${esc(x.source || '')}</div></div>
      <button class="btn second petit" data-rech="choisir" data-i="${i}">Utiliser</button></div>`).join('')}` : '';
}

sur('jeu.recherche', d => {
  if (!S.rech) return;
  Object.assign(S.rech, d);
  majFenetreRecherche();
});

async function chercherJeuVite() {
  if (S.rech) return;
  S.rech = { phase: 'connus', lecteur: '', dossiers: 0, trouves: [], choix: null };
  fenetreRecherche();
  let l;
  try { l = await rpc('jeu.rechercher'); }
  catch (e) { S.rech = null; fermerCouche(); toast(e.message, 'err'); return; }
  const choix = S.rech.choix;
  S.rech = null;
  fermerCouche();
  if (choix) return choisirJeu(choix);
  if (!l.length) { toast('Jeu introuvable. Choisis son dossier à la main.', 'err'); return; }
  if (l.length === 1) return choisirJeu(l[0].chemin);
  const r = await dialogue({
    titre: 'Plusieurs copies trouvées', texte: 'Choisis celle que tu veux utiliser.', large: true,
    html: `<div class="formulaire"><div class="radios">${l.map((c, i) => `<label class="radio"><input type="radio" name="d" value="${i}" ${i === 0 ? 'checked' : ''}>
      <span style="min-width:0"><span class="chemin-trouve">${esc(c.chemin)}</span>
        <span class="sous num"> · ${c.octets ? tailleGo(c.octets) : '?'}${c.date ? ` · ${esc(dateCourte(c.date))}` : ''}</span>${c.courant ? ' <span class="etiquette">choix actuel</span>' : ''}</span></label>`).join('')}</div></div>`,
    boutons: [{ l: 'Annuler' }, { l: 'Utiliser ce dossier', cls: 'principal', v: 'ok', defaut: true }],
  });
  if (r) await choisirJeu(l[+r.champs.d].chemin);
}

/* ===================== actions ===================== */
Object.assign(ACTIONS, {
  chercherJeu: () => chercherJeuVite(),          // remplace la recherche d'installation.js
  reverifierPC: () => verifierPC(true),
  reverifierFichiers: () => { assurerVerifJeu(true); rendre(); },
});
