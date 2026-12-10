'use strict';
/* Page Runners : une ligne par runner ; dépliée, on y renomme le runner, on voit le poids de ses caches
   (shaders, autres) et on peut les supprimer. Chargé après app.js (qui appelle ligneRunner et resumeCaches).
   Les poids sont calculés par le programme sur un fil à part (caches.mesurer), un runner après l'autre :
   rien ne bloque pendant ce temps. La suppression (caches.supprimer) est définitive et refusée pendant que le jeu tourne. */

Object.assign(S.run, { renomme: null, brouillon: '' });   // renomme : id du runner en cours de renommage
S.caches = { par: {}, enCours: false };                    // par[id] : { etat: 'mesure' | 'ok' | 'erreur', shaders, autres, … , suppression }

const tailleCache = o => {
  const en = Langue.code === 'en';
  if (o >= 1073741824) return `${nf1.format(o / 1073741824)} ${en ? 'GB' : 'Go'}`;
  if (o >= 1048576) return `${nf0.format(o / 1048576)} ${en ? 'MB' : 'Mo'}`;
  if (o >= 1024) return `${nf0.format(o / 1024)} ${en ? 'KB' : 'Ko'}`;
  return `${nf0.format(o)} ${en ? 'B' : 'o'}`;
};
const octetsCaches = c => (c && c.etat === 'ok' ? (c.shaders || 0) + (c.autres || 0) : 0);

function rendreRunnersSiVisible() {
  if (S.onglet === 'runners' && !$('#couche').firstElementChild) rendre();
}

/* ===================== mesure des caches ===================== */
async function mesurerCaches(forcer = false) {
  const C = S.caches;
  if (C.enCours) return;
  const liste = (S.init?.runners || []).filter(r => r.installe && (forcer || !C.par[r.id] || C.par[r.id].etat === 'erreur'));
  if (!liste.length) return;
  C.enCours = true;
  liste.forEach(r => { C.par[r.id] = { etat: 'mesure' }; });
  rendreRunnersSiVisible();
  for (const r of liste) {
    try { C.par[r.id] = { ...(await rpc('caches.mesurer', { runner: r.id })), etat: 'ok' }; }
    catch (e) { C.par[r.id] = { etat: 'erreur', erreur: e.message }; }
    rendreRunnersSiVisible();
  }
  C.enCours = false;
  rendreRunnersSiVisible();   // dernier dessin : relance la mesure d'un runner effacé entre-temps
}

// Lance la mesure la première fois que la page est vue (ou après un changement qui a pu modifier les caches).
function declencherCaches() {
  if (S.caches.enCours) return;
  if ((S.init?.runners || []).some(r => r.installe && !S.caches.par[r.id])) setTimeout(() => mesurerCaches(false), 0);
}
const oublierTaillesCaches = () => { if (!S.caches.enCours) S.caches.par = {}; };
sur('jeu', d => { if (!d.enCours) oublierTaillesCaches(); });          // une partie remplit les caches
sur('installation', d => { if (d && !d.enCours && d.etape === 'fini') oublierTaillesCaches(); });

/* ===================== résumé de la page ===================== */
function resumeCaches() {
  const installes = (S.init?.runners || []).filter(r => r.installe);
  if (!installes.length) return '';
  const donnees = installes.map(r => S.caches.par[r.id]);
  const attente = donnees.some(c => !c || c.etat === 'mesure');
  const total = donnees.reduce((n, c) => n + octetsCaches(c), 0);
  const shaders = donnees.reduce((n, c) => n + (c && c.etat === 'ok' ? c.shaders || 0 : 0), 0);
  return `<div class="runners-resume">
    <span>Espace pris par les caches</span>
    <span class="total num">${attente ? '<span class="point attente"></span> <span>Calcul…</span>' : esc(tailleCache(total))}</span>
    ${attente ? '' : `<span class="sous num">${shaders ? `<span>dont</span> ${esc(tailleCache(shaders))} <span>de shaders</span>` : ''}</span>`}
    <button class="lien" data-a="recalculerCaches" data-k="rc-tout" ${S.caches.enCours ? 'disabled' : ''}>Recalculer</button>
  </div>`;
}

/* ===================== une ligne de la liste ===================== */
function ligneRunner(r) {
  const ouvert = S.run.ouvert === r.id;
  const c = S.caches.par[r.id];
  const statut = [
    !r.installe ? '<span class="absent">Introuvable</span>' : '',
    r.maj ? `<span class="maj">${esc(r.maj)} disponible</span>` : '',
    r.actif ? `<span class="utilise">${ic('coche', 14)}Utilisé</span>` : '',
  ].filter(Boolean).join('<span style="color:var(--t3)">·</span>');
  const poids = r.installe ? (c && c.etat === 'ok' ? esc(tailleCache(octetsCaches(c))) : c && c.etat === 'erreur' ? '' : '<span>Calcul…</span>') : '';
  return `<div class="runner ${ouvert ? 'ouvert' : ''}">
    <button class="runner-tete" data-a="runner" data-id="${esc(r.id)}" data-k="r-${esc(r.id)}" aria-expanded="${ouvert}">
      <div style="min-width:0"><div class="nom-runner">${esc(r.nom)} <span class="version">${esc(r.version || '')}${r.saveur ? ' · ' + esc(r.saveur) : ''}</span></div>
        <div class="chemin">${esc(r.dossier || '')}</div></div>
      <span class="statut">${poids ? `<span class="runner-poids num" title="Caches">${poids}</span>` : ''}${statut}${ic(ouvert ? 'haut' : 'bas')}</span>
    </button>
    ${ouvert ? corpsRunner(r, c) : ''}
  </div>`;
}

function ligneNom(r) {
  if (S.run.renomme === r.id)
    return `<div class="rl">
      <label class="etiq" for="champ-nom">Nom</label>
      <div class="val"><input id="champ-nom" class="champ runner-nom-champ" type="text" maxlength="40" spellcheck="false" autocomplete="off"
        value="${esc(S.run.brouillon)}" placeholder="${esc(r.nomOrigine || r.nom)}" data-k="rn-${esc(r.id)}" data-id="${esc(r.id)}">
        <span class="sous">Seul l'affichage change. Vide : nom d'origine.</span></div>
      <div class="boutons"><button class="btn discret petit" data-a="annulerNom" data-k="rn-ann">Annuler</button>
        <button class="btn principal petit" data-a="validerNom" data-id="${esc(r.id)}" data-k="rn-ok">Enregistrer</button></div>
    </div>`;
  return `<div class="rl">
    <span class="etiq">Nom</span>
    <div class="val">${esc(r.nom)}${r.renomme ? `<span class="sous"><span>Nom d'origine :</span> ${esc(r.nomOrigine || '')}</span>` : ''}</div>
    <div class="boutons"><button class="btn discret petit" data-a="renommerRunner" data-id="${esc(r.id)}" data-k="rn-${esc(r.id)}">Renommer</button></div>
  </div>`;
}

// Une ligne de cache : « type » = shaders | autres.
function ligneCache(r, c, type) {
  const sh = type === 'shaders';
  const etiq = sh ? 'Cache des shaders' : 'Autres caches';
  const aide = sh ? 'Se recompile au prochain lancement : long, avec des saccades.' : 'Se recrée au prochain lancement.';
  const o = c && c.etat === 'ok' ? (sh ? c.shaders : c.autres) : 0;
  let val, sous = aide, off = true;
  if (!c || c.etat === 'mesure') { val = '<span class="point attente"></span> <span class="calcul">Calcul…</span>'; sous = ''; }
  else if (c.etat === 'erreur') { val = '<span>Illisible</span>'; sous = esc(c.erreur || ''); }
  else if (!c.existe) { val = '<span>Aucun cache</span>'; sous = ''; }
  else if (c.suppression === type) { val = '<span class="point attente"></span> <span>Suppression…</span>'; sous = 'Ça peut prendre une minute pour plusieurs Go.'; }
  else if (!o) { val = '<span>Vide</span>'; sous = ''; }
  else {
    val = `<span class="num">${esc(tailleCache(o))}</span>`;
    off = !!(S.jeu.enCours || S.tst.banc || S.prepa || c.suppression || !c.supprimable);
    if (S.jeu.enCours) sous = 'Le jeu tourne : ferme-le pour supprimer.';
    else if (S.tst.banc) sous = 'Un test est en cours : attends sa fin.';
    else if (!c.supprimable && c.raison) sous = esc(c.raison);
  }
  const gros = sh && o && c.existe && c.etat === 'ok';
  const action = c && c.etat === 'erreur'
    ? `<button class="btn discret petit" data-a="recalculerCaches" data-k="rc-${esc(r.id)}">Réessayer</button>`
    : gros
    ? `<button class="btn danger vider-shaders" data-a="supprimerCache" data-id="${esc(r.id)}" data-type="${type}" data-k="sc-${esc(r.id)}-${type}" ${off ? 'disabled' : ''}><span>Supprimer le cache des shaders</span><span class="num">${esc(tailleCache(o))}</span></button>`
    : `<button class="btn discret petit" data-a="supprimerCache" data-id="${esc(r.id)}" data-type="${type}" data-k="sc-${esc(r.id)}-${type}" ${off ? 'disabled' : ''}>Supprimer…</button>`;
  return `<div class="rl">
    <span class="etiq">${etiq}</span>
    <div class="val">${val}${sous ? `<span class="sous">${sous}</span>` : ''}</div>
    <div class="boutons">${action}</div>
  </div>`;
}

function actionsRunner(r) {
  const outils = (r.outils || []).map((o, i) =>
    `<button class="btn discret petit" data-a="ouvrir" data-quoi="outil:${i}" data-runner="${esc(r.id)}" data-k="ro-${esc(r.id)}-${i}">${esc(o)}</button>`).join('');
  return `<div class="runner-actions">
    ${!r.actif ? `<button class="btn second petit" data-a="utiliser" data-id="${esc(r.id)}" data-k="ru-${esc(r.id)}" ${S.jeu.enCours ? 'disabled' : ''}>Utiliser ce runner</button>` : ''}
    ${r.maj && r.majAuto ? `<button class="btn principal petit" data-a="majRunner" data-id="${esc(r.id)}" data-k="rm-${esc(r.id)}" ${S.jeu.enCours ? 'disabled' : ''}>Mettre à jour (${esc(r.maj)})</button>` : ''}
    <button class="btn discret petit" data-a="ouvrir" data-quoi="dossier" data-runner="${esc(r.id)}" data-k="rd-${esc(r.id)}">Ouvrir le dossier</button>
    ${r.journal ? `<button class="btn discret petit" data-a="ouvrir" data-quoi="journal" data-runner="${esc(r.id)}" data-k="rj-${esc(r.id)}">Journal</button>` : ''}
    ${r.plantages ? `<button class="btn discret petit" data-a="ouvrir" data-quoi="plantages" data-runner="${esc(r.id)}" data-k="rp-${esc(r.id)}">Plantages</button>` : ''}
    ${typeof diagBoutons === 'function' ? diagBoutons(r) : ''}
    ${outils}
    <button class="btn discret petit" data-a="retirerRunner" data-id="${esc(r.id)}" data-k="rr-${esc(r.id)}">Retirer</button>
  </div>`;
}

function corpsRunner(r, c) {
  return `<div class="runner-corps">
    ${ligneNom(r)}
    ${r.installe ? ligneCache(r, c, 'shaders') + ligneCache(r, c, 'autres') : ''}
    ${actionsRunner(r)}
  </div>`;
}

/* ===================== renommer ===================== */
function ouvrirNom(id) {
  const r = S.init.runners.find(x => x.id === id);
  if (!r) return;
  S.run.renomme = id;
  S.run.brouillon = r.nom;
  rendre();
  const champ = $('.runner-nom-champ');
  if (champ) { champ.focus(); champ.select(); }
}

async function enregistrerNom() {
  const id = S.run.renomme;
  if (!id) return;
  const champ = $('.runner-nom-champ');
  const nom = (champ ? champ.value : S.run.brouillon).trim();
  try {
    S.init = await rpc('runners.renommer', { id, nom });
    S.run.renomme = null;
    if (S.tst) S.tst.options = null;   // la liste des runners du test portait l'ancien nom
    toast(nom ? 'Runner renommé.' : 'Nom d\'origine rétabli.', 'ok');
    rendre();
  } catch (e) { toast(e.message, 'err'); }
}

document.addEventListener('input', e => { if (e.target.matches && e.target.matches('.runner-nom-champ')) S.run.brouillon = e.target.value; });
// Entrée enregistre, Échap annule le renommage (sans quitter la page).
document.addEventListener('keydown', e => {
  if (!e.target.matches || !e.target.matches('.runner-nom-champ')) return;
  if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); enregistrerNom(); }
  else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); S.run.renomme = null; rendre(); }
}, true);

/* ===================== supprimer un cache ===================== */
async function supprimerCache(id, type) {
  const r = S.init.runners.find(x => x.id === id);
  const c = S.caches.par[id];
  if (!r || !c || c.etat !== 'ok') return;
  const sh = type === 'shaders';
  const o = sh ? c.shaders : c.autres, f = sh ? c.fichiersShaders : c.fichiersAutres;
  const rep = await dialogue({
    titre: sh ? 'Supprimer le cache des shaders ?' : 'Supprimer les autres caches ?',
    html: `<div class="conf-cache">
      <div class="conf-qui">${esc(nomRunner(r))}</div>
      <div class="conf-taille num">${esc(tailleCache(o))} <span><span class="num">${nf0.format(f)}</span> <span>${f > 1 ? 'fichiers' : 'fichier'}</span></span></div>
      <p>${sh ? 'Au prochain lancement, le jeu recompile ses shaders : compte 10 à 30 minutes, avec des saccades pendant ce temps.' : 'Le jeu les recrée au prochain lancement.'}</p>
      <p>Tes sauvegardes, tes réglages et ta musique ne sont pas touchés.</p>
      <p>Suppression définitive : ces fichiers sont trop volumineux pour la corbeille de Windows.</p>
    </div>`,
    boutons: [{ l: 'Annuler', defaut: true }, { l: 'Supprimer définitivement', cls: 'danger', v: 'ok' }],
  });
  if (!rep) return;
  c.suppression = type;
  rendre();
  let ok = false, echecs = 0;
  try {
    const res = await rpc('caches.supprimer', { runner: id, type });
    ok = true; echecs = res.echecs || 0;
    toast(`${tailleCache(res.liberes)} libérés.`, 'ok');
    if (echecs) toast('Certains fichiers n\'ont pas pu être supprimés (utilisés par un autre programme).', 'err');
  } catch (e) { toast(e.message, 'err'); }
  c.suppression = null;
  // Tout est parti : on l'affiche tout de suite. Sinon (fichiers verrouillés, erreur) : on recalcule.
  if (ok && !echecs) { c[sh ? 'shaders' : 'autres'] = 0; c[sh ? 'fichiersShaders' : 'fichiersAutres'] = 0; }
  else delete S.caches.par[id];   // recalculé par declencherCaches() au prochain dessin
  rendre();
}

Object.assign(ACTIONS, {
  renommerRunner: el => ouvrirNom(el.dataset.id),
  validerNom: () => enregistrerNom(),
  annulerNom: () => { S.run.renomme = null; rendre(); },
  supprimerCache: el => supprimerCache(el.dataset.id, el.dataset.type),
  recalculerCaches: () => { S.caches.par = {}; mesurerCaches(true); },
});
// Replier une ligne abandonne un renommage en cours.
const ouvrirRunnerAvant = ACTIONS.runner;
ACTIONS.runner = el => { S.run.renomme = null; ouvrirRunnerAvant(el); };
