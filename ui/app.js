'use strict';

/* ===================== outils ===================== */
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const HOTE = window.chrome && window.chrome.webview;
const MEDIA = HOTE ? 'https://media.launcher' : '/media';
const LOCALE = Langue.code === 'en' ? 'en-US' : 'fr-FR';
const nf1 = new Intl.NumberFormat(LOCALE, { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const nf0 = new Intl.NumberFormat(LOCALE, { maximumFractionDigits: 0 });
const plur = (n, mot, motPl) => `${n} ${n > 1 ? (motPl || mot + 's') : mot}`;
const sansAccents = s => String(s ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

const ICONES = {
  jouer: '<path d="M8 5.7v12.6a.7.7 0 0 0 1.07.6l10.1-6.3a.7.7 0 0 0 0-1.2L9.07 5.1A.7.7 0 0 0 8 5.7z" fill="currentColor" stroke="none"/>',
  stop: '<rect x="6.5" y="6.5" width="11" height="11" rx="1.6" fill="currentColor" stroke="none"/>',
  bas: '<path d="M6 9l6 6 6-6"/>',
  haut: '<path d="M6 15l6-6 6 6"/>',
  fleche: '<path d="M5 12h14M13 6l6 6-6 6"/>',
  reduire: '<path d="M6 12h12"/>',
  fermer: '<path d="M7 7l10 10M17 7L7 17"/>',
  coche: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
  chercher: '<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
  dossier: '<path d="M3.5 7.5a2 2 0 0 1 2-2h3.8l2 2h7.2a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2h-13a2 2 0 0 1-2-2z"/>',
  fichier: '<path d="M7 3.5h7l4 4v13H7z"/><path d="M14 3.5v4h4"/>',
  annuler: '<path d="M9 14L4 9l5-5"/><path d="M4 9h10.5a5.5 5.5 0 0 1 0 11H11"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  cadenas: '<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
  exporter: '<path d="M12 4v11M7 10l5 5 5-5M5 19.5h14"/>',
  importer: '<path d="M12 15V4M7 9l5-5 5 5M5 19.5h14"/>',
  ouvrir: '<path d="M14 5h5v5M19 5l-8 8"/><path d="M17 14v4a1.5 1.5 0 0 1-1.5 1.5h-9A1.5 1.5 0 0 1 5 18V9a1.5 1.5 0 0 1 1.5-1.5H10"/>',
  rafraichir: '<path d="M19.5 12a7.5 7.5 0 1 1-2.2-5.3"/><path d="M19.5 4.5v4h-4"/>',
  retour: '<path d="M19 12H5M11 6l-6 6 6 6"/>',
  horloge: '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 1.8"/>',
  flacon: '<path d="M9.5 4h5M10.5 4v5.5L5.6 18a1.6 1.6 0 0 0 1.4 2.4h10a1.6 1.6 0 0 0 1.4-2.4l-4.9-8.5V4"/><path d="M8 14.5h8"/>',
  question: '<circle cx="12" cy="12" r="8.5"/><path d="M9.6 9.6a2.5 2.5 0 1 1 3.6 2.2c-.8.4-1.2 1-1.2 1.8M12 16.6v.01"/>',
};
const ic = (n, t = 16) =>
  `<svg width="${t}" height="${t}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONES[n]}</svg>`;

// Icônes des onglets : Material Symbols Rounded remplies (Google, licence Apache 2.0, voir icones/).
const ICONES_ONGLETS = {
  home: 'M160-200v-360q0-19 8.5-36t23.5-28l240-180q21-16 48-16t48 16l240 180q15 11 23.5 28t8.5 36v360q0 33-23.5 56.5T720-120H600q-17 0-28.5-11.5T560-160v-200q0-17-11.5-28.5T520-400h-80q-17 0-28.5 11.5T400-360v200q0 17-11.5 28.5T360-120H240q-33 0-56.5-23.5T160-200Z',
  tune: 'M480-120q-17 0-28.5-11.5T440-160v-160q0-17 11.5-28.5T480-360q17 0 28.5 11.5T520-320v40h280q17 0 28.5 11.5T840-240q0 17-11.5 28.5T800-200H520v40q0 17-11.5 28.5T480-120Zm-320-80q-17 0-28.5-11.5T120-240q0-17 11.5-28.5T160-280h160q17 0 28.5 11.5T360-240q0 17-11.5 28.5T320-200H160Zm160-160q-17 0-28.5-11.5T280-400v-40H160q-17 0-28.5-11.5T120-480q0-17 11.5-28.5T160-520h120v-40q0-17 11.5-28.5T320-600q17 0 28.5 11.5T360-560v160q0 17-11.5 28.5T320-360Zm160-80q-17 0-28.5-11.5T440-480q0-17 11.5-28.5T480-520h320q17 0 28.5 11.5T840-480q0 17-11.5 28.5T800-440H480Zm160-160q-17 0-28.5-11.5T600-640v-160q0-17 11.5-28.5T640-840q17 0 28.5 11.5T680-800v40h120q17 0 28.5 11.5T840-720q0 17-11.5 28.5T800-680H680v40q0 17-11.5 28.5T640-600Zm-480-80q-17 0-28.5-11.5T120-720q0-17 11.5-28.5T160-760h320q17 0 28.5 11.5T520-720q0 17-11.5 28.5T480-680H160Z',
  layers: 'M161-366q-16-12-15.5-31.5T162-429q11-8 24-8t24 8l270 209 270-209q11-8 24-8t24 8q16 12 16.5 31.5T799-366L529-156q-22 17-49 17t-49-17L161-366Zm270 8L201-537q-31-24-31-63t31-63l230-179q22-17 49-17t49 17l230 179q31 24 31 63t-31 63L529-358q-22 17-49 17t-49-17Z',
  speed: 'M418-340q25 25 63 23.5t55-27.5l169-253q9-14-2.5-25.5T677-625L424-456q-26 18-28.5 54.5T418-340ZM204-160q-22 0-40.5-9.5T134-198q-26-47-40-97.5T80-400q0-83 31.5-156T197-683q54-54 127-85.5T480-800q82 0 154 31t126 84.5q54 53.5 86 125T879-406q1 55-12.5 107.5T825-198q-11 19-29.5 28.5T755-160H204Z',
  memory: 'M360-400v-160q0-17 11.5-28.5T400-600h160q17 0 28.5 11.5T600-560v160q0 17-11.5 28.5T560-360H400q-17 0-28.5-11.5T360-400Zm0 240v-40h-80q-33 0-56.5-23.5T200-280v-80h-40q-17 0-28.5-11.5T120-400q0-17 11.5-28.5T160-440h40v-80h-40q-17 0-28.5-11.5T120-560q0-17 11.5-28.5T160-600h40v-80q0-33 23.5-56.5T280-760h80v-40q0-17 11.5-28.5T400-840q17 0 28.5 11.5T440-800v40h80v-40q0-17 11.5-28.5T560-840q17 0 28.5 11.5T600-800v40h80q33 0 56.5 23.5T760-680v80h40q17 0 28.5 11.5T840-560q0 17-11.5 28.5T800-520h-40v80h40q17 0 28.5 11.5T840-400q0 17-11.5 28.5T800-360h-40v80q0 33-23.5 56.5T680-200h-80v40q0 17-11.5 28.5T560-120q-17 0-28.5-11.5T520-160v-40h-80v40q0 17-11.5 28.5T400-120q-17 0-28.5-11.5T360-160Zm320-120v-400H280v400h400Z',
};
const icOnglet = n => `<svg viewBox="0 -960 960 960" fill="currentColor" aria-hidden="true"><path d="${ICONES_ONGLETS[n]}"/></svg>`;

function quand(iso) {
  if (!iso) return '';
  const d = new Date(iso);
  const h = d.toLocaleTimeString(LOCALE, { hour: '2-digit', minute: '2-digit' });
  const jour = x => x.toDateString();
  const en = Langue.code === 'en';
  if (jour(d) === jour(new Date())) return en ? `today at ${h}` : `aujourd'hui à ${h}`;
  if (jour(d) === jour(new Date(Date.now() - 864e5))) return en ? `yesterday at ${h}` : `hier à ${h}`;
  const date = d.toLocaleDateString(LOCALE, { day: 'numeric', month: 'short' });
  return en ? `${date} at ${h}` : `le ${date} à ${h}`;
}
function duree(min) {
  min = Math.max(0, Math.round(min || 0));
  return min < 60 ? `${min} min` : `${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')}`;
}
const minutesDepuis = iso => (Date.now() - new Date(iso).getTime()) / 60000;
const go = mo => mo == null ? '—' : nf1.format(mo / 1024);

/* ===================== pont avec le programme ===================== */
const attente = new Map();
const ecouteurs = {};
let numero = 0;
function rpc(m, p = {}) {
  if (!HOTE) return window.MAQUETTE ? window.MAQUETTE.rpc(m, p) : Promise.reject(new Error('Hors du launcher'));
  return new Promise((ok, ko) => {
    const id = ++numero;
    attente.set(id, { ok, ko });
    HOTE.postMessage({ id, m, p });
  });
}
function sur(ev, f) { (ecouteurs[ev] ||= []).push(f); }
function recevoir(d) {
  if (d.id) {
    const r = attente.get(d.id);
    if (!r) return;
    attente.delete(d.id);
    d.ok ? r.ok(d.r) : r.ko(new Error(d.err || 'Erreur'));
  } else if (d.ev) (ecouteurs[d.ev] || []).forEach(f => f(d.data));
}
if (HOTE) HOTE.addEventListener('message', e => recevoir(e.data));
else if (window.MAQUETTE) window.MAQUETTE.ecouter(recevoir);

/* ===================== état ===================== */
const S = {
  onglet: 'accueil',
  init: null,
  jeu: { enCours: false, etape: 'pret' },
  stats: null,
  session: null,
  sessionFinie: false,
  reg: { runner: null, vue: null, index: new Map(), sous: 'essentiels', brouillon: new Map(), recherche: '', histo: null, histoOuvert: null },
  pre: { runner: null, liste: null, choix: null, apercu: null },
  tst: {},
  run: { ouvert: null },
};
const ONGLETS = ['accueil', 'reglages', 'tests', 'runners'];
// Les presets vivent dans Réglages (sous-menu « Presets »).
const surPresets = () => S.onglet === 'reglages' && S.reg.sous === 'presets';
const ra = () => S.init?.runners?.find(r => r.actif) || null;
const nomRunner = r => r ? `${r.nom} ${r.version || ''}`.trim() : '';

/* ===================== accueil ===================== */
function etatJeu() {
  const j = S.jeu;
  if (S.tst.banc) return { point: 'attente', texte: 'Test automatique en cours' };
  if (!j.enCours) return { point: '', texte: 'Prêt' };
  switch (j.etape) {
    case 'demarrage': return { point: 'attente', texte: 'Démarrage' };
    case 'chargement': return { point: 'attente', texte: 'Chargement' };
    case 'arret': return { point: 'attente', texte: 'Arrêt' };
    default: return { point: 'ok', texte: j.depuis ? `En jeu · ${duree(minutesDepuis(j.depuis))}` : 'En jeu' };
  }
}

// Une rangée de chiffres : [valeur, unité, libellé, mauvais?]
const rangee = items => `<div class="chiffres">${items.map(([v, u, l, mauvais]) =>
  `<div><span class="v${mauvais ? ' mauvais' : ''}">${v}${u ? `<small>${u}</small>` : ''}</span><span class="l">${l}</span></div>`).join('')}</div>`;

function blocStats(st) {
  if (!st) return `<span class="etiquette-session">En direct</span>${rangee([['—', '', 'fps de base'], ['—', '', 'GPU'], ['—', '', 'VRAM'], ['—', '', 'Puissance']])}`;
  return `<span class="etiquette-session">En direct</span>${rangee([
    [st.fps ?? '—', st.fps != null ? 'fps' : '', st.fpsEcran != null ? `de base · ${st.fpsEcran} à l'écran` : 'de base (avant génération)', st.fps != null && st.fps < 30],
    [st.gpu ?? '—', st.gpu != null ? '%' : '', 'GPU'],
    [st.vramMo != null ? go(st.vramMo) : '—', st.vramMo != null ? `/ ${nf0.format((st.vramTotaleMo || 0) / 1024)} Go` : '', 'VRAM'],
    [st.watts != null ? nf0.format(st.watts) : '—', st.watts != null ? 'W' : '', 'Puissance'],
  ])}`;
}

function blocSession(s) {
  if (!s) return `<span class="etiquette-session">Aucune session pour l'instant</span>`;
  const titre = S.sessionFinie ? 'Session terminée' : `Dernière session · ${quand(s.fin)}`;
  const dureeTxt = duree(s.dureeMin);
  return `<span class="etiquette-session">${esc(titre)}${s.preset ? ` · ${esc(s.preset)}` : ''}</span>${rangee([
    [esc(dureeTxt), '', 'Durée'],
    [s.fpsMoy != null ? nf0.format(s.fpsMoy) : '—', s.fpsMoy != null ? 'fps' : '', 'Moyenne'],
    [s.fps5 ?? '—', s.fps5 != null ? 'fps' : '', '5 % bas', s.fps5 != null && s.fps5 < 30],
    [s.plantage ? 'Oui' : 'Non', '', 'Plantage', s.plantage],
  ])}`;
}

function vueAccueil() {
  const bienvenue = typeof besoinBienvenue === 'function' && besoinBienvenue();
  document.body.toggleAttribute('data-bienvenue', bienvenue);
  if (bienvenue) return vueBienvenue();
  const r = ra();
  const j = S.jeu;
  const e = etatJeu();
  const contexte = [esc(r?.console || 'Series S')];
  if (r?.preset) contexte.push(`preset ${esc(r.preset)}`);
  const s = S.session;
  const alerte = s && s.plantage && !j.enCours
    ? `<div class="alerte"><span class="point err"></span><span>Le jeu a planté ${quand(s.fin)}, après ${duree(s.dureeMin)}.</span>
         ${typeof diagAlerte === 'function' ? diagAlerte(s) : ''}
         <button class="lien" data-a="ouvrir" data-quoi="plantages" data-runner="${esc(s.runner)}" data-k="voir-plantage">Voir le rapport</button></div>`
    : '';

  let bouton;
  if (S.tst.banc)
    bouton = `<button class="jouer verre neutre" data-a="onglet" data-o="tests" data-k="jouer" data-defaut="1">TEST…</button>`;
  else if (!j.enCours)
    bouton = `<button class="jouer verre" data-a="jouer" data-k="jouer" data-defaut="1" ${r && r.installe ? '' : 'disabled'}>JOUER</button>`;
  else if (j.etape === 'arret')
    bouton = `<button class="jouer verre neutre" data-k="jouer" data-defaut="1" disabled>ARRÊT…</button>`;
  else
    bouton = `<button class="jouer verre neutre" data-a="arreter" data-k="jouer" data-defaut="1">ARRÊTER</button>`;

  const selecteur = r
    ? `<button class="selecteur" data-a="menuRunner" data-k="selecteur" ${j.enCours ? 'disabled' : ''}>via ${esc(nomRunner(r))}${r.maj ? ` <span class="maj">· ${esc(r.maj)} disponible</span>` : ''}${ic('haut', 14)}</button>`
    : `<button class="selecteur" data-a="onglet" data-o="runners" data-k="selecteur">Ajouter un runner${ic('haut', 14)}</button>`;

  return `<section class="accueil">
    <div class="infos">
      <div class="etat-jeu"><span class="point ${e.point}"></span><span>${esc(e.texte)}</span></div>
      <h1 class="titre-jeu">${esc(S.init?.titreJeu || S.init?.marque || '')}</h1>
      <div class="contexte">${contexte.join('<span class="sep">·</span>')}</div>
      ${alerte}
      <div class="session" id="bloc-session">${j.enCours ? blocStats(S.stats) : blocSession(s)}</div>
    </div>
    <div class="action">${bouton}${selecteur}</div>
  </section>`;
}

/* ===================== réglages ===================== */
function indexer(v) {
  const idx = new Map();
  for (const f of v.fichiers || [])
    for (const sec of f.sections || [])
      for (const s of sec.reglages || []) idx.set(`${f.id}|${s.cle}`, { f: f.id, s });
  S.reg.index = idx;
}

function controle(fid, s, val, off) {
  const k = `${fid}|${s.cle}`;
  const dis = off ? 'disabled' : '';
  const attrs = `data-f="${esc(fid)}" data-c="${esc(s.cle)}"`;
  if (s.min != null && s.max != null) {
    const estDefaut = !/^-?\d+$/.test(val);
    const n = estDefaut ? (s.defaut != null ? s.defaut : Math.round((s.min + s.max) / 2)) : Number(val);
    const p = ((n - s.min) / (s.max - s.min) * 100).toFixed(1);
    return `<div class="curseur">
      <input type="range" min="${s.min}" max="${s.max}" step="1" value="${n}" class="${estDefaut ? 'defaut' : ''}" style="--p:${p}%"
        data-a="curseur" ${attrs} data-k="c-${esc(k)}" aria-label="${esc(s.nom)}" ${dis}>
      <span class="valeur num">${estDefaut ? (s.defaut != null ? `Par défaut (${s.defaut})` : 'Par défaut') : n}</span>
      <button class="btn discret petit" data-a="valeur" ${attrs} data-v="${fid === 'jeu' ? 'default' : ''}" data-k="d-${esc(k)}" ${estDefaut || off ? 'disabled' : ''} aria-label="Revenir au réglage du jeu">${ic('annuler', 14)}</button>
    </div>`;
  }
  if (s.libre) {
    const champ = `<input class="champ" type="text" spellcheck="false" style="width:${s.dossier ? 260 : 280}px" placeholder="${esc(s.placeholder || 'Par défaut')}"
      value="${esc(val === 'default' ? '' : val)}" data-a="libre" ${attrs} data-k="t-${esc(k)}" ${dis}>`;
    if (!s.dossier) return champ;
    return `<div class="dossier">${champ}
      <button class="btn second petit" data-a="musiqueChoisir" ${attrs} data-k="mc-${esc(k)}" ${dis}>Choisir le dossier</button>
      <button class="btn discret petit" data-a="musiqueOuvrir" ${attrs} data-k="mo-${esc(k)}">Ouvrir le dossier</button></div>`;
  }
  const opts = (s.options || []).slice();
  if (!opts.some(o => o.v === val)) opts.push({ v: val, l: val === '' ? 'Vide' : val });
  const longueur = opts.reduce((a, o) => a + o.l.length, 0);
  if (opts.length <= 5 && longueur <= 34)
    return `<div class="segments" role="group" aria-label="${esc(s.nom)}">${opts.map((o, i) =>
      `<button data-a="valeur" ${attrs} data-v="${esc(o.v)}" data-k="v-${esc(k)}-${i}" aria-pressed="${o.v === val}" ${dis}>${esc(o.l)}</button>`).join('')}</div>`;
  const choisi = opts.find(o => o.v === val);
  return `<button class="liste" data-a="liste" ${attrs} data-k="l-${esc(k)}" ${dis}><span>${esc(choisi ? choisi.l : val)}</span>${ic('bas', 14)}</button>`;
}

function ligneReglage(fid, s, verrou) {
  const k = `${fid}|${s.cle}`;
  const b = S.reg.brouillon;
  const val = b.has(k) ? b.get(k) : s.valeur;
  const note = s.impose ? `Remplacé au lancement par ${s.impose.source} : ${s.impose.variable} = ${s.impose.valeur}` : '';
  // Pastilles : texte + icône (jamais la couleur seule).
  const pastilles = [
    s.experimental ? `<span class="pastille">${ic('flacon', 12)}Expérimental</span>` : '',
    s.aConfirmer ? `<span class="pastille">${ic('question', 12)}À confirmer</span>` : '',
    s.prochain ? `<span class="pastille">${ic('horloge', 12)}Au prochain lancement</span>` : '',
  ].join('');
  return `<div class="reglage${verrou ? ' verrou' : ''}">
    <div>
      <div class="nom">${b.has(k) ? '<span class="modifie" title="Changement non appliqué"></span>' : ''}${esc(s.nom)}${pastilles}</div>
      ${s.desc ? `<div class="desc">${esc(s.desc)}</div>` : ''}
      ${note ? `<div class="note">${esc(note)}</div>` : ''}
    </div>
    <div class="ctrl">${controle(fid, s, val, verrou)}</div>
  </div>`;
}

const vide = (titre, texte) => `<div class="vide"><strong>${esc(titre)}</strong>${esc(texte)}</div>`;

function corpsEssentiels(v) {
  let html = '';
  for (const g of v.essentiels || []) {
    const lignes = (g.reglages || []).map(ref => S.reg.index.get(`${ref.fichier}|${ref.cle}`)).filter(Boolean);
    if (!lignes.length) continue;
    html += `<div class="titre-section">${esc(g.titre)}</div>` + lignes.map(x => ligneReglage(x.f, x.s, v.verrou)).join('');
  }
  return html || vide('Pas d\'essentiels pour ce runner', 'Tous ses réglages sont dans Avancé.');
}

// Filtre de recherche commun à Lancement et Avancé : tous les mots doivent apparaître (sans accents).
function filtreRecherche() {
  const mots = sansAccents(S.reg.recherche.trim()).split(/\s+/).filter(Boolean)
    .map(m => new RegExp('(^|[^a-z0-9])' + m.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')));
  return s => mots.every(rx => rx.test(sansAccents(`${s.nom} ${s.cle.replace(/_/g, ' ')} ${s.desc}`)));
}
const barreRecherche = () => `<div class="recherche">${ic('chercher', 16)}<input class="champ" type="text" spellcheck="false" placeholder="Chercher un réglage (ombres, eau, textures…)"
    value="${esc(S.reg.recherche)}" data-a="recherche" data-k="recherche"></div>`;
// Un fichier de réglages de lancement a des catégories (T2's Daddy) quand ses sections ne portent pas le nom du fichier.
const parCategories = f => (f.sections || []).some(sec => sec.id !== f.id);

function corpsLancement(v) {
  const trouve = filtreRecherche();
  let html = '';
  let total = 0, cat = false;
  for (const f of v.fichiers || []) {
    if (f.format === 'larp-ini') continue;
    if (parCategories(f)) {
      if (!cat) { html += barreRecherche(); cat = true; }
      if (f.erreur) { html += vide(f.nom, f.erreur); continue; }
      for (const sec of f.sections) {
        const lignes = sec.reglages.filter(trouve);
        if (!lignes.length) continue;
        total += lignes.length;
        html += `<div class="titre-section">${esc(sec.nom)}</div>` + lignes.map(s => ligneReglage(f.id, s, v.verrou)).join('');
      }
      continue;
    }
    html += `<div class="titre-section">${esc(f.nom)}</div>`;
    if (f.erreur) { html += vide('Lecture impossible', f.erreur); continue; }
    for (const sec of f.sections) html += sec.reglages.map(s => ligneReglage(f.id, s, v.verrou)).join('');
  }
  if (cat && !total) html += vide('Aucun réglage trouvé', 'Essaie un autre mot : lancement, sauvegarde, DLSS, mémoire…');
  return html || vide('Rien à régler au lancement', 'Ce runner ne déclare pas de réglages de lancement.');
}

function corpsAvance(v) {
  const trouve = filtreRecherche();
  let html = barreRecherche();
  let total = 0;
  for (const f of v.fichiers || []) {
    // Les options à catégories du runner (T2's Daddy) se cherchent ici aussi, avec celles du jeu.
    if (f.format !== 'larp-ini' && !parCategories(f)) continue;
    if (f.erreur) { html += vide(f.nom, f.erreur); continue; }
    for (const sec of f.sections) {
      const lignes = sec.reglages.filter(trouve);
      if (!lignes.length) continue;
      total += lignes.length;
      html += `<div class="titre-section">${esc(sec.nom)}</div>` + lignes.map(s => ligneReglage(f.id, s, v.verrou)).join('');
    }
  }
  if (!total) html += vide('Aucun réglage trouvé', 'Essaie un autre mot : ombre, reflet, eau, texture, distance…');
  return html;
}

// Un onglet de T2's Daddy : ses sections dans l'ordre du menu F10. Avec une recherche : les réglages trouvés dans tous les onglets.
function corpsOnglet(v, id) {
  const o = v.onglets.find(x => x.id === id);
  if (!o) return vide('Onglet introuvable', 'Choisis un autre onglet.');
  const refs = sec => sec.reglages.map(ref => S.reg.index.get(`${ref.fichier}|${ref.cle}`)).filter(Boolean);
  let html = barreRecherche();
  if (S.reg.recherche.trim()) {
    const trouve = filtreRecherche();
    let total = 0;
    for (const t of v.onglets)
      for (const sec of t.sections) {
        if (sec.special) continue;
        const lignes = refs(sec).filter(x => trouve(x.s));
        if (!lignes.length) continue;
        total += lignes.length;
        html += `<div class="titre-section">${esc(t.nom)} · ${esc(sec.nom)}</div>` + lignes.map(x => ligneReglage(x.f, x.s, v.verrou)).join('');
      }
    return html + (total ? '' : vide('Aucun réglage trouvé', 'Essaie un autre mot : ombre, reflet, eau, texture, volume, Spotify…'));
  }
  if (id === 'image' || id === 'avance')
    for (const f of v.fichiers || []) if (f.erreur) html += vide(f.nom, f.erreur);
  for (const sec of o.sections) {
    if (sec.special === 'f9') { html += corpsPanneau(true); continue; }
    const lignes = refs(sec);
    if (!lignes.length) continue;
    html += `<div class="titre-section">${esc(sec.nom)}</div>` + lignes.map(x => ligneReglage(x.f, x.s, v.verrou)).join('');
  }
  return html;
}

function ligneDiff(c) {
  return `<div class="ligne"><span>${esc(c.nom)}</span><span class="valeurs num"><span class="avant">${esc(c.avantL || 'Par défaut')}</span>${ic('fleche', 14)}<span>${esc(c.apresL || 'Par défaut')}</span></span></div>`;
}

function corpsHistorique() {
  const h = S.reg.histo;
  if (!h) return `<div class="vide">Lecture de l'historique…</div>`;
  if (!h.length) return vide('Aucun changement pour l\'instant', 'Chaque réglage appliqué, preset chargé ou retour arrière sera noté ici, avec une copie des fichiers d\'avant.');
  return h.map(e => {
    const ouvert = S.reg.histoOuvert === e.id;
    return `<div class="runner compact ${ouvert ? 'ouvert' : ''}">
      <button class="runner-tete" data-a="histo" data-id="${esc(e.id)}" data-k="h-${esc(e.id)}" aria-expanded="${ouvert}">
        <div><div class="nom-runner" style="font-size:14px;font-weight:500">${esc(e.source)}</div>
        <div class="chemin">${esc(quand(e.date))} · ${plur(e.changements.length, 'changement')}</div></div>
        ${ic(ouvert ? 'haut' : 'bas')}
      </button>
      ${ouvert ? `<div class="diff">${e.changements.map(ligneDiff).join('')}</div>
        <div class="runner-actions" style="padding-top:16px"><button class="btn second petit" data-a="restaurer" data-id="${esc(e.id)}" data-k="hr-${esc(e.id)}" ${S.jeu.enCours ? 'disabled' : ''}>${ic('annuler', 14)}Revenir à l'état d'avant</button></div>` : ''}
    </div>`;
  }).join('');
}

// T2's Daddy : les réglages sont rangés comme dans le menu F10 du runner (onglets et sections de fiches\t2.json) ;
// ce sont ces onglets qui remplacent Lancement, Avancé et Panneau F9.
const ongletsT2 = v => (v && v.t2 && v.onglets && v.onglets.length) ? v.onglets : null;
const surOngletT2 = () => S.reg.sous.startsWith('o:');

function vueReglages() {
  const r = ra();
  const v = S.reg.runner === r?.id ? S.reg.vue : null;
  const mem = S.reg.ongletsMem && S.reg.ongletsMem.runner === r?.id ? S.reg.ongletsMem.onglets : null;   // pendant la relecture, garde les onglets déjà connus
  const onglets = ongletsT2(v) || (v ? null : mem);
  if (ongletsT2(v)) S.reg.ongletsMem = { runner: r.id, onglets };
  if (onglets) {
    if (!['essentiels', 'presets', 'historique'].includes(S.reg.sous) && !onglets.some(o => 'o:' + o.id === S.reg.sous)) S.reg.sous = 'essentiels';
  } else if (S.reg.sous === 'f9' && v && !v.t2) S.reg.sous = 'essentiels';   // runner sans panneau F9
  else if (surOngletT2() && v) S.reg.sous = 'essentiels';
  const sous = onglets
    ? [['essentiels', 'Essentiels'], ...onglets.map(o => ['o:' + o.id, o.nom]), ['presets', 'Presets'], ['historique', 'Historique']]
    : [['essentiels', 'Essentiels'], ['lancement', 'Lancement'], ['avance', 'Avancé'], ...(v && v.t2 ? [['f9', 'Panneau F9']] : []), ['presets', 'Presets'], ['historique', 'Historique']];
  const nav = `<div class="sous-nav">${sous.map(([id, l]) =>
    `<button data-a="sousReg" data-s="${id}" data-k="sr-${id}" aria-current="${S.reg.sous === id}">${l}</button>`).join('')}</div>`;
  let corps;
  if (!r) corps = vide('Aucun runner', 'Ajoute un runner dans l\'onglet Runners.');
  else if (S.reg.sous === 'presets') corps = corpsPresets();
  else if (S.reg.sous === 'f9') corps = corpsPanneau();
  else if (!v) corps = `<div class="vide">Lecture des réglages…</div>`;
  else if (surOngletT2()) corps = corpsOnglet(v, S.reg.sous.slice(2));
  else corps = ({ essentiels: corpsEssentiels, lancement: corpsLancement, avance: corpsAvance, historique: corpsHistorique })[S.reg.sous](v);
  const verrou = v && v.verrou && !['historique', 'presets', 'f9'].includes(S.reg.sous)
    ? `<div class="bandeau">${ic('cadenas')}<span>Le jeu tourne : les réglages sont en lecture seule jusqu'à sa fermeture.</span></div>` : '';
  const n = S.reg.brouillon.size + (onglets && typeof changementsF9 === 'function' ? changementsF9() : 0);
  const barre = n && !['historique', 'presets', 'f9'].includes(S.reg.sous)
    ? `<div class="barre-appliquer"><span class="compte">${plur(n, 'changement')} non ${n > 1 ? 'appliqués' : 'appliqué'}</span>
        <button class="btn discret" data-a="annulerBrouillon" data-k="ab">Annuler</button>
        <button class="btn principal" data-a="appliquer" data-k="ap" ${v && v.verrou || (onglets && S.f9.b && !saisieValideF9()) ? 'disabled' : ''}>Appliquer</button></div>` : '';
  return `<section class="page">
    <div class="page-tete"><h1>Réglages</h1><div class="meta">${esc(nomRunner(r))}${r && r.preset ? ` · preset ${esc(r.preset)}` : ''}</div></div>
    ${r ? barrePresets(r) : ''}
    <div class="page-corps"><div>${nav}</div>
      <div class="colonne"><div class="defile" data-defile="reg-${S.reg.sous}">${verrou}${corps}${barre}</div></div>
    </div>
  </section>`;
}

/* ===================== barre des presets (en haut de Réglages) ===================== */
// Toujours visible, quelle que soit la sous-section : preset actuel, appliquer un profil ou une config, enregistrer, gérer.
function barrePresets(r) {
  const L = S.pre.runner === r.id ? S.pre.liste : null;
  if (!L && !S.pre.enCours) {
    S.pre.enCours = true;
    setTimeout(() => rechargerPresets().catch(() => { }).finally(() => { S.pre.enCours = false; }), 0);
  }
  const actif = L ? L.find(p => p.actif) : null;
  const nom = actif ? actif.nom : r.preset || null;
  return `<div class="barre-presets">
    <div class="bp-actuel"><span class="bp-etiquette">Preset actuel</span><span class="bp-nom">${nom ? esc(nom) : 'Personnalisé'}</span></div>
    <button class="liste" data-a="menuPresets" data-k="bp-liste" ${L && !S.jeu.enCours ? '' : 'disabled'} ${S.jeu.enCours ? 'title="Ferme le jeu pour charger un preset."' : ''}><span>Appliquer un preset</span>${ic('bas', 14)}</button>
    <button class="btn second petit" data-a="enregistrerPreset" data-k="bp-enreg" ${L ? '' : 'disabled'}>Enregistrer</button>
    <button class="btn discret petit" data-a="gererPresets" data-k="bp-gerer" ${surPresets() ? 'disabled' : ''}>Gérer</button>
  </div>`;
}

async function appliquerPresetBarre(id) {
  const r = ra();
  const p = (S.pre.liste || []).find(x => x.id === id);
  if (!r || !p) return;
  await essayer(async () => {
    const a = await rpc('presets.apercu', { runner: r.id, id });
    if (!a.changements.length) { toast("Rien ne change : c'est déjà ta config actuelle."); return; }
    const rep = await dialogue({
      titre: `Appliquer « ${p.nom} » ?`, texte: `${plur(a.changements.length, 'réglage change', 'réglages changent')}. Retour possible dans l'historique.`,
      html: `<div class="diff diff-dialogue">${a.changements.map(ligneDiff).join('')}</div>`, large: true,
      boutons: [{ l: 'Annuler' }, { l: 'Appliquer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!rep) return;
    const n = await rpc('presets.charger', { runner: r.id, id });
    toast(`« ${p.nom} » chargé : ${plur(n, 'réglage changé', 'réglages changés')}.`, 'ok');
    S.pre.choix = id; S.pre.apercu = null; S.reg.vue = null;
    await rechargerInit(); await rechargerPresets(); await rechargerReglages();
  });
}

/* ===================== presets ===================== */
const TYPES = { profil: 'Profil prêt', config: 'Ta config' };

function corpsPresets() {
  const r = ra();
  const L = S.pre.runner === r?.id ? S.pre.liste : null;
  const occupe = !!S.tst.banc || S.jeu.enCours;
  const groupe = (titre, type, videTexte) => {
    const items = (L || []).filter(p => p.type === type);
    return `<div class="titre-section">${titre}</div>` + (items.length
      ? items.map(p => `<button class="preset" data-a="choisirPreset" data-id="${esc(p.id)}" data-k="p-${esc(p.id)}" aria-current="${S.pre.choix === p.id}">
          <span>${esc(p.nom)}</span>${p.actif ? `<span class="etiquette">${ic('coche', 14)}Chargé</span>` : ''}</button>`).join('')
      : `<div class="preset" style="cursor:default;color:var(--t3);font-size:13px">${videTexte}</div>`);
  };
  return `<div class="presets-corps"><div class="presets-liste">
    <div class="presets-auto"><button class="btn principal" data-a="testAuto" data-k="pa" ${r && !occupe ? '' : 'disabled'}${occupe ? ' title="Un test ou le jeu est en cours."' : ''}>Trouver les meilleurs réglages</button>
      <span class="aide">Le launcher essaie les profils prêts sur ton PC et garde le plus beau qui tient 30 fps.</span></div>
    <div class="boutons" style="margin-bottom:20px">
      <button class="btn second" data-a="enregistrerPreset" data-k="pe" ${r ? '' : 'disabled'}>Enregistrer la config actuelle</button>
      <button class="btn discret" data-a="importerPreset" data-k="pi" ${r ? '' : 'disabled'}>Importer…</button>
    </div>
    <div class="liste-presets">${L ? groupe('Profils prêts', 'profil', '') + groupe('Mes configs', 'config', 'Aucune config enregistrée.') : '<div class="vide">Lecture…</div>'}</div></div>
    <div class="presets-detail">${detailPreset(L)}</div></div>`;
}

function detailPreset(L) {
  const p = (L || []).find(x => x.id === S.pre.choix);
  if (!p) return vide('Choisis un preset', 'Tu verras exactement ce qui change avant de le charger.');
  const a = S.pre.apercu && S.pre.apercu.id === p.id ? S.pre.apercu : null;
  const date = p.date ? ` · enregistrée le ${esc(p.date)}` : '';
  let diff;
  if (!a) diff = `<div class="vide" style="padding:24px 0">Comparaison avec tes réglages…</div>`;
  else if (!a.changements.length) diff = `<div class="vide" style="padding:24px 0">Rien ne change : c'est déjà ta config actuelle.</div>`;
  else diff = `<div class="diff">${a.changements.map(ligneDiff).join('')}</div>`;
  const ignores = a && a.ignores ? `<p class="sous-titre" style="margin-top:12px">${plur(a.ignores, 'réglage ignoré', 'réglages ignorés')} : ce runner ne les a pas.</p>` : '';
  const verrou = S.jeu.enCours;
  const config = p.type === 'config';
  return `<div class="detail">
    <h2>${esc(p.nom)}</h2>
    <div class="sous-titre">${TYPES[p.type]} · ${plur(p.nb, 'réglage')}${date}</div>
    ${p.desc ? `<p class="sous-titre" style="margin-top:12px;color:var(--t2);font-size:14px">${esc(p.desc)}</p>` : ''}
    <div class="titre-section">Ce qui change si tu le charges</div>
    ${diff}${ignores}
    <div class="boutons">
      <button class="btn principal" data-a="chargerPreset" data-k="pc" ${verrou || !a || !a.changements.length ? 'disabled' : ''}>Charger</button>
      <button class="btn second" data-a="dupliquerPreset" data-k="pd">Dupliquer</button>
      <button class="btn discret" data-a="exporterPreset" data-k="px">Exporter…</button>
      ${config ? `<button class="btn discret" data-a="renommerPreset" data-k="pr">Renommer</button>
        <button class="btn discret" data-a="remplacerPreset" data-k="pm">Remplacer par les réglages actuels</button>
        <button class="btn discret" data-a="supprimerPreset" data-k="ps">Supprimer</button>` : ''}
    </div>
    ${verrou ? `<p class="sous-titre" style="margin-top:12px">Ferme le jeu pour charger un preset.</p>` : ''}
  </div>`;
}

/* ===================== runners ===================== */
function vueRunners() {
  const L = S.init?.runners || [];
  const pc = S.init?.pc || {};
  const lignes = L.map(r => {
    const ouvert = S.run.ouvert === r.id;
    const statut = [
      !r.installe ? '<span class="absent">Introuvable</span>' : '',
      r.maj ? `<span class="maj">${esc(r.maj)} disponible</span>` : '',
      r.actif ? `<span class="utilise">${ic('coche', 14)}Utilisé</span>` : '',
    ].filter(Boolean).join('<span style="color:var(--t3)">·</span>');
    const outils = (r.outils || []).map((o, i) =>
      `<button class="btn discret petit" data-a="ouvrir" data-quoi="outil:${i}" data-runner="${esc(r.id)}" data-k="ro-${esc(r.id)}-${i}">${esc(o)}</button>`).join('');
    return `<div class="runner ${ouvert ? 'ouvert' : ''}">
      <button class="runner-tete" data-a="runner" data-id="${esc(r.id)}" data-k="r-${esc(r.id)}" aria-expanded="${ouvert}">
        <div style="min-width:0"><div class="nom-runner">${esc(r.nom)} <span class="version">${esc(r.version || '')}${r.saveur ? ' · ' + esc(r.saveur) : ''}</span></div>
        <div class="chemin">${esc(r.dossier || '')}</div></div>
        <span class="statut">${statut}${ic(ouvert ? 'haut' : 'bas')}</span>
      </button>
      ${ouvert ? `<div class="runner-actions">
        ${!r.actif ? `<button class="btn second petit" data-a="utiliser" data-id="${esc(r.id)}" data-k="ru-${esc(r.id)}" ${S.jeu.enCours ? 'disabled' : ''}>Utiliser ce runner</button>` : ''}
        ${r.maj && r.majAuto ? `<button class="btn principal petit" data-a="majRunner" data-id="${esc(r.id)}" data-k="rm-${esc(r.id)}" ${S.jeu.enCours ? 'disabled' : ''}>Mettre à jour (${esc(r.maj)})</button>` : ''}
        <button class="btn discret petit" data-a="ouvrir" data-quoi="dossier" data-runner="${esc(r.id)}" data-k="rd-${esc(r.id)}">Ouvrir le dossier</button>
        ${r.journal ? `<button class="btn discret petit" data-a="ouvrir" data-quoi="journal" data-runner="${esc(r.id)}" data-k="rj-${esc(r.id)}">Journal</button>` : ''}
        ${r.plantages ? `<button class="btn discret petit" data-a="ouvrir" data-quoi="plantages" data-runner="${esc(r.id)}" data-k="rp-${esc(r.id)}">Plantages</button>` : ''}
        ${typeof diagBoutons === 'function' ? diagBoutons(r) : ''}
        ${outils}
        <button class="btn discret petit" data-a="retirerRunner" data-id="${esc(r.id)}" data-k="rr-${esc(r.id)}">Retirer</button>
      </div>` : ''}
    </div>`;
  }).join('');
  const pcItems = [['Carte graphique', pc.gpu], ['Mémoire vidéo', pc.vramGo && `${pc.vramGo} Go`], ['Processeur', pc.cpu],
    ['Mémoire vive', pc.ramGo && `${pc.ramGo} Go`], ['Écran', pc.ecran], ['Fréquence', pc.hz && `${pc.hz} Hz`]];
  return `<section class="page">
    <div class="page-tete"><h1>Runners</h1>
      <div class="boutons"><button class="btn discret" data-a="verifierMaj" data-k="vm">Vérifier les mises à jour</button>
      <button class="btn second" data-a="ajouterRunner" data-k="ar">Ajouter un runner…</button></div></div>
    <div class="page-corps seul"><div class="colonne"><div class="defile" data-defile="runners">
      ${typeof bandeauMajLauncher === 'function' ? bandeauMajLauncher() : ''}
      ${typeof blocJeu === 'function' ? blocJeu() : ''}
      <div class="titre-section">Runners</div>
      <div class="runners">${lignes || vide('Aucun runner', 'Ajoute ton premier runner : choisis son programme, le launcher reconnaît le reste.')}</div>
      <div class="pc launcher-reglages"><div class="titre-section">Launcher</div>
        <div class="ligne-jeu"><div><div class="nom-runner" style="font-size:14px">Langue</div><div class="chemin">${esc(S.init?.marque || '')} ${esc(S.init?.version || '')}</div></div>
          <div class="boutons"><span class="segments" role="group" aria-label="Langue">
            <button data-a="langue" data-l="fr" data-k="lg-fr" aria-pressed="${Langue.code === 'fr'}" lang="fr">Français</button>
            <button data-a="langue" data-l="en" data-k="lg-en" aria-pressed="${Langue.code === 'en'}" lang="en">English</button></span>
            ${S.init?.depot ? `<button class="btn discret petit" data-a="verifierLauncher" data-k="vl">Vérifier les mises à jour du launcher</button>` : ''}</div></div>
      </div>
      <div class="pc"><div class="titre-section">Ce PC</div><dl class="pc-grille">${pcItems.map(([t, v]) =>
        `<div><dt>${t}</dt><dd>${esc(v || '—')}</dd></div>`).join('')}</dl></div>
      ${typeof blocVerifPC === 'function' ? blocVerifPC() : ''}
    </div></div></div>
  </section>`;
}

/* ===================== rendu et navigation ===================== */
const VUES = { accueil: vueAccueil, reglages: vueReglages, tests: () => vueTests(), runners: vueRunners };

/* Image de fond : lue dans le dossier du jeu, dès qu'il est connu. Elle est reprise à chaque rendu
   (le guide du premier lancement trouve le jeu après le démarrage, sans relancer le launcher). */
function chargerFond() {
  const i = S.init;
  const cle = i && i.fond && i.dossierJeu ? i.dossierJeu : '';
  const art = $('#fond .art');
  if (!art || S.fondCle === cle) return;
  S.fondCle = cle;
  if (!cle) { art.classList.remove('prete'); art.style.backgroundImage = ''; return; }
  const url = `${MEDIA}/fond.png?d=${encodeURIComponent(cle)}`;
  const img = new Image();
  img.onload = () => {
    if (S.fondCle !== cle) return;
    art.style.backgroundImage = `url("${url}")`;
    art.classList.add('prete');
  };
  img.onerror = () => { if (S.fondCle === cle) S.fondCle = null; };   // fichier absent : réessayé au prochain rendu
  img.src = url;
}

function rendre(entree = false) {
  chargerFond();
  const vue = $('#vue');
  const actif = document.activeElement;
  const k = actif && actif.dataset ? actif.dataset.k : null;
  const curseurTexte = actif && typeof actif.selectionStart === 'number' ? actif.selectionStart : null;
  const ancien = $('.defile', vue);
  const defiles = $$('.defile', vue).map(d => [d.dataset.defile, d.scrollTop]);
  vue.innerHTML = VUES[S.onglet]();
  for (const [nom, haut] of defiles) {
    const d = vue.querySelector(`.defile[data-defile="${nom}"]`);
    if (d) { d.style.scrollBehavior = 'auto'; d.scrollTop = haut; d.style.scrollBehavior = ''; }
  }
  if (entree) { vue.classList.remove('entree'); void vue.offsetWidth; vue.classList.add('entree'); }
  if (k) {
    const el = document.querySelector(`[data-k="${CSS.escape(k)}"]`);
    if (el && !el.disabled) {
      el.focus({ preventScroll: true });
      if (curseurTexte != null && el.setSelectionRange) try { el.setSelectionRange(curseurTexte, curseurTexte); } catch { }
    }
  }
  void ancien;
  poserVerres();
}

/* Verre liquide (verre.js) : réglages par taille d'élément. Les petits boutons ronds n'ont pas
   de prisme (franges et texte dédoublé sur un petit élément). */
const VERRES = {
  dock: { bord: 24, force: 46, prisme: 0.18, flou: 1, saturation: 1.7, lumiere: 1.08 },
  bouton: { bord: 34, force: 58, prisme: 0.18, flou: 0, saturation: 1.7, lumiere: 1.05 },
  rond: { bord: 7, force: 8, prisme: 0, flou: 8, saturation: 1.4 },
};
function poserVerres() {
  if (typeof Verre === 'undefined') return;
  $$('.jouer.verre').forEach(b => Verre.poser(b, VERRES.bouton));
}

/* Pastille de l'onglet actif : se place sous l'onglet choisi (glisse quand on change). */
function placerCurseurOnglet(animer = true) {
  const c = $('.dock .curseur-onglet');
  const b = $('.dock .onglet[aria-selected="true"]');
  if (!c || !b) return;
  c.classList.toggle('sans-anim', !animer);
  c.style.left = `${b.offsetLeft}px`;
  c.style.width = `${b.offsetWidth}px`;
  if (!animer) { void c.offsetWidth; c.classList.toggle('sans-anim', false); }
}

function allerA(cible) {
  let [o, sous] = String(cible).split(':');
  if (o === 'presets') { o = 'reglages'; sous = 'presets'; }   // ancien onglet, maintenant dans Réglages
  if (!ONGLETS.includes(o)) return;
  if (o === 'reglages' && sous) S.reg.sous = sous;
  if (o === 'tests' && S.onglet !== 'tests' && S.tst.vue !== 'resultat') S.tst.vue = 'liste';
  const change = S.onglet !== o;
  S.onglet = o;
  document.body.dataset.onglet = o;
  $$('.onglet').forEach(b => b.setAttribute('aria-selected', String(b.dataset.o === o)));
  placerCurseurOnglet(S.curseurPlace === true);
  S.curseurPlace = true;
  fermerCouche();
  rendre(change);
  charger(o);
  if (navClavierActive()) requestAnimationFrame(focusDefaut);
}
window.allerA = allerA;

async function charger(o) {
  const r = ra();
  if (o === 'tests') return essayer(chargerTests);
  if (!r) return;
  try {
    if (o === 'reglages') {
      // Runner T2's Daddy : le menu du jeu a pu changer son launcher.ini, on relit à chaque ouverture.
      if (S.reg.runner !== r.id || !S.reg.vue || S.reg.vue.t2) await rechargerReglages();
      if (S.reg.sous === 'historique') await rechargerHisto();
      if (S.reg.sous === 'presets') await chargerPresets();
      if (S.reg.sous === 'f9') await chargerPanneau();
    } else if (o === 'tests') {
      await chargerTests();
    }
  } catch (e) { toast(e.message, 'err'); }
}

async function chargerPresets() {
  await rechargerPresets();
  if (!S.pre.choix && S.pre.liste && S.pre.liste.length) {
    const actif = S.pre.liste.find(p => p.actif);
    S.pre.choix = (actif || S.pre.liste[0]).id;
  }
  await rechargerApercu();
}
async function rechargerReglages() {
  const r = ra();
  if (!r) return;
  const v = await rpc('reglages.lire', { runner: r.id });
  if (S.reg.runner !== r.id) S.reg.brouillon.clear();
  S.reg.runner = r.id;
  S.reg.vue = v;
  indexer(v);
  for (const k of [...S.reg.brouillon.keys()]) if (!S.reg.index.has(k)) S.reg.brouillon.delete(k);
  if (S.onglet === 'reglages') rendre();
}
async function rechargerHisto() {
  const r = ra();
  S.reg.histo = await rpc('historique.lister', { runner: r.id });
  if (S.onglet === 'reglages') rendre();
}
async function rechargerPresets() {
  const r = ra();
  if (!r) return;
  const l = await rpc('presets.lister', { runner: r.id });
  if (S.pre.runner !== r.id) { S.pre.choix = null; S.pre.apercu = null; }
  S.pre.runner = r.id;
  S.pre.liste = l;
  if (S.pre.choix && !l.some(p => p.id === S.pre.choix)) S.pre.choix = null;
  if (S.onglet === 'reglages' || S.onglet === 'tests') rendre();
}
async function rechargerApercu() {
  const r = ra();
  if (!r || !S.pre.choix) return;
  const id = S.pre.choix;
  const a = await rpc('presets.apercu', { runner: r.id, id });
  if (S.pre.choix === id) { S.pre.apercu = a; if (surPresets()) rendre(); }
}
async function rechargerInit() {
  S.init = await rpc('init');
  rendre();
}
function oublierCaches() {
  S.reg.vue = null; S.reg.histo = null; S.reg.brouillon.clear();
  S.pre.liste = null; S.pre.choix = null; S.pre.apercu = null;
}

/* ===================== menus, dialogues, toasts ===================== */
let surFermeture = null;
// Retire les écouteurs d'un menu ouvert (clic dehors, défilement, fenêtre).
let finMenu = null;
function fermerCouche(valeur = null) {
  if (finMenu) { const f = finMenu; finMenu = null; f(); }
  const c = $('#couche');
  if (!c.firstElementChild) return;
  const retourFocus = c.dataset.retour;
  c.innerHTML = '';
  delete c.dataset.retour;
  const f = surFermeture;
  surFermeture = null;
  if (f) f(valeur);
  if (retourFocus) { const el = document.querySelector(`[data-k="${CSS.escape(retourFocus)}"]`); if (el) el.focus({ preventScroll: true }); }
}

function ouvrirMenu(ancre, items, choix) {
  fermerCouche();
  const c = $('#couche');
  c.dataset.retour = ancre.dataset.k || '';
  c.innerHTML = `<div class="menu" role="menu">${items.map((it, i) => it.sep ? '<hr>' : it.titre ? `<div class="menu-titre">${esc(it.titre)}</div>` :
    `<button role="menuitem" data-i="${i}" ${it.desactive ? 'disabled' : ''}><span>${esc(it.l)}${it.sous ? `<span class="sous"> · ${esc(it.sous)}</span>` : ''}</span>
      <span class="coche">${it.coche ? ic('coche', 14) : ''}</span></button>`).join('')}</div>`;
  const menu = c.firstElementChild;
  const a = ancre.getBoundingClientRect();
  const larg = Math.max(menu.offsetWidth, a.width);
  menu.style.minWidth = `${a.width}px`;
  let haut = a.bottom + 6;
  if (haut + menu.offsetHeight > innerHeight - 12) haut = Math.max(12, a.top - menu.offsetHeight - 6);
  menu.style.top = `${haut}px`;
  menu.style.left = `${Math.min(Math.max(12, a.right - larg), innerWidth - larg - 12)}px`;
  menu.addEventListener('click', e => {
    const b = e.target.closest('button[data-i]');
    if (!b || b.disabled) return;
    const it = items[+b.dataset.i];
    fermerCouche();
    choix(it);
  });
  const cible = $$('button[data-i]', menu).find(b => items[+b.dataset.i].coche) || $('button[data-i]:not([disabled])', menu);
  if (cible) cible.focus({ preventScroll: true });

  // Fermeture : clic hors du menu, nouveau clic sur le bouton qui l'a ouvert
  // (bascule), défilement de la page, fenêtre redimensionnée ou quittée.
  const k = ancre.dataset.k || '';
  const surAncre = t => ancre.contains(t) || (k && t.closest && t.closest(`[data-k="${CSS.escape(k)}"]`));
  ancre.setAttribute('aria-expanded', 'true');
  const dehors = e => {
    if (menu.contains(e.target)) return;
    const bascule = surAncre(e.target);
    fermerCouche();
    if (bascule) {
      // Le clic qui suit ce mousedown rouvrirait le menu : on l'avale.
      const avale = ev => { ev.stopPropagation(); ev.preventDefault(); };
      document.addEventListener('click', avale, { capture: true, once: true });
      setTimeout(() => document.removeEventListener('click', avale, true), 500);
    }
  };
  const defile = e => { if (!menu.contains(e.target)) fermerCouche(); };
  const quitte = () => fermerCouche();
  document.addEventListener('mousedown', dehors, true);
  document.addEventListener('scroll', defile, true);
  addEventListener('resize', quitte);
  addEventListener('blur', quitte);
  finMenu = () => {
    document.removeEventListener('mousedown', dehors, true);
    document.removeEventListener('scroll', defile, true);
    removeEventListener('resize', quitte);
    removeEventListener('blur', quitte);
    const a = (k && document.querySelector(`[data-k="${CSS.escape(k)}"]`)) || ancre;
    a.setAttribute('aria-expanded', 'false');
  };
}

function dialogue({ titre, texte = '', html = '', boutons, large = false }) {
  fermerCouche();
  return new Promise(resoudre => {
    const c = $('#couche');
    c.dataset.retour = document.activeElement && document.activeElement.dataset ? document.activeElement.dataset.k || '' : '';
    c.innerHTML = `<div class="voile"><div class="dialogue${large ? ' large' : ''}" role="dialog" aria-modal="true" aria-label="${esc(titre)}">
      <h2>${esc(titre)}</h2>${texte ? `<p>${esc(texte)}</p>` : ''}${html}
      <div class="boutons">${boutons.map((b, i) => `<button class="btn ${b.cls || 'discret'}" data-i="${i}">${esc(b.l)}</button>`).join('')}</div>
    </div></div>`;
    const voile = c.firstElementChild;
    const dlg = voile.firstElementChild;
    surFermeture = v => resoudre(v);
    voile.addEventListener('mousedown', e => { if (e.target === voile) fermerCouche(null); });
    dlg.addEventListener('click', e => {
      const b = e.target.closest('button[data-i]');
      if (!b) return;
      const def = boutons[+b.dataset.i];
      const champs = Object.fromEntries($$('input[name]', dlg)
        .filter(i => !(i.type === 'radio' || i.type === 'checkbox') || i.checked)
        .map(i => [i.name, i.type === 'checkbox' ? 'on' : i.value]));
      fermerCouche(def.v == null ? null : { v: def.v, champs });
    });
    dlg.addEventListener('keydown', e => {
      if (e.key === 'Enter' && e.target.matches('input')) {
        e.preventDefault();
        const i = boutons.findIndex(b => b.defaut);
        if (i >= 0) $(`button[data-i="${i}"]`, dlg).click();
      }
    });
    const premier = $('input', dlg) || $(`button[data-i="${Math.max(0, boutons.findIndex(b => b.defaut))}"]`, dlg);
    if (premier) { premier.focus(); if (premier.select) premier.select(); }
  });
}

function toast(texte, type = '') {
  const t = document.createElement('div');
  t.className = 'toast';
  t.innerHTML = `${type === 'err' ? '<span class="point err"></span>' : type === 'ok' ? '<span class="point ok"></span>' : ''}<span>${esc(texte)}</span>`;
  $('#toasts').appendChild(t);
  setTimeout(() => { t.classList.add('part'); setTimeout(() => t.remove(), 250); }, type === 'err' ? 6000 : 3500);
}

async function essayer(f) {
  try { return await f(); } catch (e) { toast(e.message, 'err'); return undefined; }
}

// Lien ou URI de playlist Spotify → « spotify:playlist:ID » (comme src\Musique.cs) ; null si ce n'en est pas un.
function uriPlaylistSpotify(saisie) {
  const t = saisie.trim().replace(/^[<"]+|[>"]+$/g, '');
  const m = /^(?:https?:\/\/)?open\.spotify\.com\/(?:intl-[a-z]{2,3}\/|embed\/)?playlist\/([A-Za-z0-9]{10,40})(?:[\/?#].*)?$/i.exec(t)
    || /^spotify:playlist:([A-Za-z0-9]{10,40})$/i.exec(t) || /^spotify:user:[^:]+:playlist:([A-Za-z0-9]{10,40})$/i.exec(t);
  return m ? 'spotify:playlist:' + m[1] : null;
}

/* ===================== actions ===================== */
function poserValeur(fid, cle, v) {
  const x = S.reg.index.get(`${fid}|${cle}`);
  if (!x) return;
  const k = `${fid}|${cle}`;
  if (v === x.s.valeur) S.reg.brouillon.delete(k); else S.reg.brouillon.set(k, v);
}

const ACTIONS = {
  onglet: el => allerA(el.dataset.o),
  reduire: () => rpc('fenetre.reduire'),
  fermer: () => rpc('fenetre.fermer'),

  jouer: () => essayer(async () => {
    S.jeu = { enCours: true, etape: 'demarrage' };
    S.sessionFinie = false;
    rendre();
    try { await rpc('jeu.lancer'); }
    catch (e) { S.jeu = { enCours: false, etape: 'pret' }; rendre(); throw e; }
  }),
  arreter: async () => {
    const r = await dialogue({
      titre: 'Arrêter le jeu ?', texte: 'Le jeu se ferme tout de suite. Ce qui n\'est pas sauvegardé est perdu.',
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Arrêter le jeu', cls: 'danger', v: 'ok' }],
    });
    if (r) essayer(() => rpc('jeu.arreter'));
  },
  menuRunner: el => {
    const L = S.init.runners;
    ouvrirMenu(el, [
      ...L.map(r => ({ l: nomRunner(r), sous: r.installe ? (r.saveur || '') : 'introuvable', coche: r.actif, id: r.id, desactive: !r.installe })),
      { sep: true },
      { l: 'Gérer les runners', gerer: true },
    ], it => {
      if (it.gerer) return allerA('runners');
      if (it.coche) return;
      choisirRunner(it.id);
    });
  },
  ouvrir: el => essayer(() => rpc('systeme.ouvrir', { quoi: el.dataset.quoi, runner: el.dataset.runner || ra()?.id })),

  sousReg: el => {
    S.reg.sous = el.dataset.s;
    if (S.reg.sous === 'historique') { S.reg.histo = null; essayer(rechargerHisto); }
    if (S.reg.sous === 'f9' || S.reg.sous === 'o:interface') essayer(chargerPanneau);
    if (S.reg.sous === 'presets') essayer(chargerPresets);
    else if (!S.reg.vue && ra()) essayer(rechargerReglages);
    rendre();
  },
  valeur: el => { poserValeur(el.dataset.f, el.dataset.c, el.dataset.v); rendre(); },
  liste: el => {
    const x = S.reg.index.get(`${el.dataset.f}|${el.dataset.c}`);
    if (!x) return;
    const k = `${el.dataset.f}|${el.dataset.c}`;
    const val = S.reg.brouillon.has(k) ? S.reg.brouillon.get(k) : x.s.valeur;
    ouvrirMenu(el, (x.s.options || []).map(o => ({ l: o.l, v: o.v, coche: o.v === val })), it => {
      poserValeur(el.dataset.f, el.dataset.c, it.v);
      rendre();
      const b = document.querySelector(`[data-k="${CSS.escape(el.dataset.k)}"]`);
      if (b) b.focus({ preventScroll: true });
    });
  },
  annulerBrouillon: () => { S.reg.brouillon.clear(); if (ongletsT2(S.reg.vue) && S.f9.d) annulerF9(); rendre(); },
  musiqueChoisir: el => essayer(async () => {
    const k = `${el.dataset.f}|${el.dataset.c}`;
    const x = S.reg.index.get(k);
    const actuel = S.reg.brouillon.has(k) ? S.reg.brouillon.get(k) : x?.s.valeur;
    const d = await rpc('musique.choisirDossier', { runner: ra()?.id, dossier: actuel || '' });
    if (!d) return;
    poserValeur(el.dataset.f, el.dataset.c, d);
    rendre();
  }),
  musiqueOuvrir: el => essayer(async () => {
    const k = `${el.dataset.f}|${el.dataset.c}`;
    const x = S.reg.index.get(k);
    const actuel = S.reg.brouillon.has(k) ? S.reg.brouillon.get(k) : x?.s.valeur;
    await rpc('musique.ouvrirDossier', { runner: ra()?.id, dossier: actuel || '' });
  }),
  appliquer: () => essayer(async () => {
    const r = ra();
    const changements = [...S.reg.brouillon].map(([k, valeur]) => { const [fichier, cle] = k.split('|'); return { fichier, cle, valeur }; });
    const f9 = ongletsT2(S.reg.vue) && changementsF9() > 0;   // le panneau F9 se règle dans l'onglet Interface, avec le reste
    if (f9 && !saisieValideF9()) throw new Error("Le panneau F9 n'est pas valide : un code couleur est faux, ou aucune mesure n'est cochée.");
    const n = changements.length ? await rpc('reglages.appliquer', { runner: r.id, changements }) : 0;
    S.reg.brouillon.clear();
    if (f9) await ecrireF9();
    toast(n ? `${plur(n, 'réglage appliqué', 'réglages appliqués')}. Retour possible dans l'historique.` : f9 ? 'Panneau F9 enregistré. Il s\'applique au prochain affichage en jeu.' : 'Rien à changer.', 'ok');
    await rechargerReglages();
    await rechargerInit();
    S.pre.liste = null;
  }),
  histo: el => { S.reg.histoOuvert = S.reg.histoOuvert === el.dataset.id ? null : el.dataset.id; rendre(); },
  restaurer: async el => {
    const r = await dialogue({
      titre: 'Revenir à l\'état d\'avant ?', texte: 'Les fichiers reprennent les valeurs d\'avant ce changement. Ce retour est lui-même noté dans l\'historique.',
      boutons: [{ l: 'Annuler' }, { l: 'Revenir', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      const n = await rpc('historique.restaurer', { runner: ra().id, id: el.dataset.id });
      toast(n ? `${plur(n, 'réglage remis', 'réglages remis')} comme avant.` : 'Déjà dans cet état.', 'ok');
      S.reg.histoOuvert = null;
      await rechargerReglages(); await rechargerHisto(); await rechargerInit();
      S.pre.liste = null;
    });
  },

  menuPresets: el => {
    const L = S.pre.liste || [];
    const profils = L.filter(p => p.type === 'profil'), configs = L.filter(p => p.type === 'config');
    const ligne = p => ({ l: p.nom, id: p.id, coche: p.actif });
    ouvrirMenu(el, [
      { titre: 'Profils prêts' }, ...profils.map(ligne),
      { sep: true },
      { titre: 'Mes configs' }, ...(configs.length ? configs.map(ligne) : [{ l: 'Aucune config enregistrée.', desactive: true }]),
    ], it => appliquerPresetBarre(it.id));
  },
  gererPresets: () => { S.reg.sous = 'presets'; essayer(chargerPresets); rendre(); },
  choisirPreset: el => { S.pre.choix = el.dataset.id; S.pre.apercu = null; rendre(); essayer(rechargerApercu); },
  chargerPreset: () => essayer(async () => {
    const r = ra();
    const p = S.pre.liste.find(x => x.id === S.pre.choix);
    const n = await rpc('presets.charger', { runner: r.id, id: p.id });
    toast(`« ${p.nom} » chargé : ${plur(n, 'réglage changé', 'réglages changés')}.`, 'ok');
    S.reg.vue = null;
    await rechargerInit(); await rechargerPresets(); await rechargerApercu();
  }),
  enregistrerPreset: async () => {
    const r = await dialogue({
      titre: 'Enregistrer la config actuelle', texte: 'Une photo complète de tes réglages actuels, que tu pourras recharger plus tard.',
      html: `<div class="formulaire"><label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${Langue.code === 'en' ? 'My config' : 'Ma config'}"></label></div>`,
      boutons: [{ l: 'Annuler' }, { l: 'Enregistrer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      const id = await rpc('presets.enregistrer', { runner: ra().id, nom: r.champs.nom });
      S.pre.choix = id;
      toast(`Config « ${r.champs.nom.trim()} » enregistrée.`, 'ok');
      await rechargerPresets(); await rechargerApercu(); await rechargerInit();
    });
  },
  importerPreset: () => essayer(async () => {
    const id = await rpc('presets.importer', { runner: ra().id });
    if (!id) return;
    S.pre.choix = id;
    toast('Config importée.', 'ok');
    await rechargerPresets(); await rechargerApercu();
  }),
  exporterPreset: () => essayer(async () => {
    const chemin = await rpc('presets.exporter', { runner: ra().id, id: S.pre.choix });
    if (chemin) toast('Config exportée.', 'ok');
  }),
  dupliquerPreset: () => essayer(async () => {
    const id = await rpc('presets.dupliquer', { runner: ra().id, id: S.pre.choix });
    S.pre.choix = id;
    toast('Copie créée dans Mes configs.', 'ok');
    await rechargerPresets(); await rechargerApercu();
  }),
  renommerPreset: async () => {
    const p = S.pre.liste.find(x => x.id === S.pre.choix);
    const r = await dialogue({
      titre: 'Renommer la config',
      html: `<div class="formulaire"><label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${esc(p.nom)}"></label></div>`,
      boutons: [{ l: 'Annuler' }, { l: 'Renommer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      S.pre.choix = await rpc('presets.renommer', { runner: ra().id, id: p.id, nom: r.champs.nom });
      await rechargerPresets(); await rechargerApercu(); await rechargerInit();
    });
  },
  remplacerPreset: async () => {
    const p = S.pre.liste.find(x => x.id === S.pre.choix);
    const r = await dialogue({
      titre: `Remplacer « ${p.nom} » ?`, texte: 'La config prend la valeur de tous tes réglages actuels.',
      boutons: [{ l: 'Annuler' }, { l: 'Remplacer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      await rpc('presets.remplacer', { runner: ra().id, id: p.id });
      toast(`« ${p.nom} » mise à jour.`, 'ok');
      await rechargerPresets(); await rechargerApercu(); await rechargerInit();
    });
  },
  supprimerPreset: async () => {
    const p = S.pre.liste.find(x => x.id === S.pre.choix);
    const r = await dialogue({
      titre: `Supprimer « ${p.nom} » ?`, texte: 'Le fichier part dans la corbeille du launcher (dossier donnees\\corbeille) : rien n\'est effacé pour de bon.',
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Supprimer', cls: 'danger', v: 'ok' }],
    });
    if (!r) return;
    essayer(async () => {
      await rpc('presets.supprimer', { runner: ra().id, id: p.id });
      S.pre.choix = null; S.pre.apercu = null;
      await rechargerPresets(); await rechargerInit();
    });
  },


  runner: el => { S.run.ouvert = S.run.ouvert === el.dataset.id ? null : el.dataset.id; rendre(); },
  langue: el => essayer(async () => {
    const l = el.dataset.l;
    if (l === Langue.code) return;
    await rpc('langue.choisir', { langue: l });
    localStorage.setItem('langue', l);
    location.reload();
  }),
  verifierLauncher: () => essayer(async () => {
    S.init = await rpc('launcher.verifier');
    toast(S.init.majLauncher ? `${S.init.marque} ${S.init.majLauncher.version} est disponible.` : 'Le launcher est à jour.', 'ok');
    rendre();
    if (S.init.majLauncher) proposerMajs((S.init.majs || []).filter(m => m.type === 'launcher'), true);
  }),
  utiliser: el => choisirRunner(el.dataset.id),
  verifierMaj: () => essayer(async () => {
    S.init = await rpc('maj.verifier');
    const n = S.init.runners.filter(r => r.maj).length;
    toast(n ? `${plur(n, 'mise à jour disponible', 'mises à jour disponibles')}.` : 'Tout est à jour.', 'ok');
    rendre();
    proposerMajs((S.init.majs || []).filter(m => m.type === 'runner'), true);
  }),
  retirerRunner: async el => {
    const run = S.init.runners.find(x => x.id === el.dataset.id);
    const r = await dialogue({
      titre: `Retirer ${nomRunner(run)} ?`,
      texte: 'Sa fiche part dans la corbeille du launcher. Rien n\'est effacé dans le dossier du runner, ni ses réglages, ni ses sauvegardes.',
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Retirer', cls: 'danger', v: 'ok' }],
    });
    if (!r) return;
    essayer(async () => {
      S.init = await rpc('runners.retirer', { id: run.id });
      S.run.ouvert = null;
      oublierCaches();
      rendre();
    });
  },
};

async function choisirRunner(id) {
  await essayer(async () => {
    S.init = await rpc('runner.choisir', { id });
    oublierCaches();
    rendre();
    charger(S.onglet);
    toast(`Runner : ${nomRunner(ra())}.`);
  });
}

document.addEventListener('click', e => {
  const el = e.target.closest('[data-a]');
  if (!el || el.disabled || el.closest('#couche')) return;
  if (el.matches('input')) return;
  const f = ACTIONS[el.dataset.a];
  if (f) f(el, e);
});

document.addEventListener('input', e => {
  const el = e.target;
  if (el.dataset.a === 'curseur') {
    poserValeur(el.dataset.f, el.dataset.c, el.value);
    const x = S.reg.index.get(`${el.dataset.f}|${el.dataset.c}`);
    el.classList.remove('defaut');
    el.style.setProperty('--p', `${((el.value - x.s.min) / (x.s.max - x.s.min) * 100).toFixed(1)}%`);
    el.parentElement.querySelector('.valeur').textContent = el.value;
  } else if (el.dataset.a === 'recherche') {
    S.reg.recherche = el.value;
    rendre();
  }
});
document.addEventListener('change', e => {
  const el = e.target;
  if (el.dataset.a === 'curseur') rendre();
  else if (el.dataset.a === 'libre') {
    let v = el.value.trim();
    if (v && el.dataset.c === 'LARP_SPOTIFY_SOURCE') {
      const uri = uriPlaylistSpotify(v);
      if (!uri) { toast('Ce n\'est pas un lien de playlist Spotify. Colle un lien du type https://open.spotify.com/playlist/… ou spotify:playlist:…', 'err'); return; }
      v = uri;
    }
    poserValeur(el.dataset.f, el.dataset.c, v || (el.dataset.f === 'jeu' ? 'default' : ''));
    rendre();
  }
});

// Bande du haut : déplacement de la fenêtre si WebView2 ne gère pas app-region.
$('.poignee').addEventListener('mousedown', e => {
  if (e.button !== 0 || e.target.closest('button')) return;
  rpc('fenetre.deplacer').catch(() => { });
});

/* ===================== clavier ===================== */
const navClavierActive = () => document.documentElement.classList.contains('nav-clavier');
function navClavier() { document.documentElement.classList.add('nav-clavier'); }
document.addEventListener('mousedown', () => document.documentElement.classList.remove('nav-clavier'), true);

function focusDefaut() {
  const couche = $('#couche').firstElementChild;
  const racine = couche || $('#vue');
  const el = (!couche && $('[data-defaut]:not([disabled])', racine)) || $('[aria-current="true"]', racine) || $('button:not([disabled]), input:not([disabled])', racine);
  if (el) el.focus({ preventScroll: false });
}

function retour() {
  if ($('#couche').firstElementChild) { fermerCouche(null); return; }
  if (S.onglet !== 'accueil') allerA('accueil');
}

document.addEventListener('keydown', e => {
  if (e.key === 'Escape') { e.preventDefault(); retour(); return; }
  if (e.key === 'Tab') navClavier();
});

/* ===================== événements du programme ===================== */
sur('jeu', d => {
  const avant = S.jeu.enCours;
  S.jeu = d;
  if (d.enCours) S.sessionFinie = false;
  if (!d.enCours) S.stats = null;
  if (avant !== d.enCours) { S.reg.vue = null; if (S.onglet === 'reglages') essayer(rechargerReglages); }
  rendre();
});
sur('stats', st => {
  S.stats = st;
  if (S.onglet === 'accueil' && S.jeu.enCours) {
    const l = $('#bloc-session');
    if (l) l.innerHTML = blocStats(st);
  }
});
sur('session', s => {
  S.session = s;
  S.sessionFinie = !s.plantage;
  if (s.plantage) toast('Le jeu a planté. Le rapport est sur l\'accueil.', 'err');
  rechargerInit().catch(() => { });
});
sur('erreur', d => toast(d.message, 'err'));
sur('runners', d => { S.init = d; rendre(); });
/* ===================== démarrage ===================== */
async function demarrer() {
  $('.fenetre [data-a="reduire"]').innerHTML = ic('reduire', 16);
  $('.fenetre [data-a="fermer"]').innerHTML = ic('fermer', 16);
  $$('.dock .onglet').forEach(b => { b.innerHTML = `${icOnglet(b.dataset.ico)}<span>${esc(b.textContent.trim())}</span>`; });
  if (typeof Verre !== 'undefined') {
    Verre.poser($('.dock'), VERRES.dock);
    $$('.fenetre button').forEach(b => Verre.poser(b, VERRES.rond));
  }
  // La police change la largeur des onglets : replacer la pastille une fois chargée.
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(() => placerCurseurOnglet(false));
  try {
    S.init = await rpc('init');
  } catch (e) {
    $('#vue').innerHTML = `<section class="page">${vide('Le launcher n\'a pas pu démarrer', e.message)}</section>`;
    return;
  }
  // Langue choisie dans le launcher : la page est rechargée une fois si elle diffère (formats des nombres).
  if (S.init.langue && S.init.langue !== localStorage.getItem('langue')) {
    localStorage.setItem('langue', S.init.langue);
    if (S.init.langue !== Langue.code) { location.reload(); return; }
  }
  S.jeu = S.init.jeu || S.jeu;
  S.session = S.init.derniereSession || null;
  if (S.init.banc) S.tst.banc = S.init.banc.progression ? { enCours: true, ...S.init.banc.progression } : { enCours: true, id: S.init.banc.id, texte: 'Préparation' };
  chargerFond();
  allerA('accueil');
  if (typeof proposerMajs === 'function' && S.init.majs && S.init.majs.length) proposerMajs(S.init.majs);
  setInterval(() => { if (S.onglet === 'accueil' && S.jeu.enCours && !$('#couche').firstElementChild) rendre(); }, 30000);
}
document.addEventListener('DOMContentLoaded', demarrer);
