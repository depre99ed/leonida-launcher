'use strict';
/* Onglet Sauvegardes : coffre des sauvegardes du jeu (une copie à chaque nouvelle version), retour à une
   version, réglages de l'assistant, import depuis d'autres runners. Chargé après app.js et tests.js. */

ONGLETS.push('sauvegardes');
VUES.sauvegardes = () => vueSauvegardes();
// Material Symbols Rounded « save » (remplie), comme les autres onglets.
ICONES_ONGLETS.sauvegardes = 'M200-120q-33 0-56.5-23.5T120-200v-560q0-33 23.5-56.5T200-840h447q16 0 30.5 6t25.5 17l114 114q11 11 17 25.5t6 30.5v447q0 33-23.5 56.5T760-120H200Zm280-120q50 0 85-35t35-85q0-50-35-85t-85-35q-50 0-85 35t-35 85q0 50 35 85t85 35ZM280-560h280q17 0 28.5-11.5T600-600v-80q0-17-11.5-28.5T560-720H280q-17 0-28.5 11.5T240-680v80q0 17 11.5 28.5T280-560Z';
ICONES.epingle = '<path d="M9 4.5h6l-.8 5.2 2.8 3.3v1.5H7V13l2.8-3.3z"/><path d="M12 14.5V20"/>';

S.sau = { d: null, erreur: null, runner: null, ouverts: new Set(), imp: null };

const MINUTES_PROPOSITION = [0, 5, 10, 15, 20, 30, 60];
const SOURCES_SAUV = { game: 'Auto du jeu', combo: 'Combo', prompt: 'Proposition', importee: 'Importée' };
const ETATS_IMPORT = { nouveau: 'Nouveau', plusrecent: 'Plus récent', identique: 'Identique', plusancien: 'Plus ancien', different: 'Différent' };
const VISIBLES_PAR_EMPLACEMENT = 5;

/* ===================== formats ===================== */
const dateJeu = iso => new Date(iso).toLocaleString(LOCALE, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
function ilYa(iso) {
  const m = Math.max(0, Math.round(minutesDepuis(iso)));
  const en = Langue.code === 'en';
  if (m < 1) return en ? 'just now' : 'à l\'instant';
  if (m < 60) return en ? `${m} min ago` : `il y a ${m} min`;
  if (m < 1440) return en ? `${Math.round(m / 60)} h ago` : `il y a ${Math.round(m / 60)} h`;
  if (m < 2880) return en ? 'yesterday' : 'hier';
  return en ? `${Math.round(m / 1440)} d ago` : `il y a ${Math.round(m / 1440)} j`;
}
const tailleSauv = o => {
  const en = Langue.code === 'en';
  return o >= 1048576 ? `${nf1.format(o / 1048576)} ${en ? 'MB' : 'Mo'}` : `${nf0.format(Math.max(1, o / 1024))} ${en ? 'KB' : 'Ko'}`;
};
const urlVignette = v => v ? (v.startsWith('data:') ? v : `${MEDIA}/${v}`) : null;

function trouverVersion(id) {
  for (const e of S.sau.d?.emplacements || []) for (const v of e.versions) if (v.id === id) return { ...v, conteneur: e.conteneur };
  return null;
}

/* ===================== données ===================== */
async function chargerSauvegardes() {
  const r = ra();
  const s = S.sau;
  if (!r) { s.d = { etat: 'sans-runner' }; s.erreur = null; if (S.onglet === 'sauvegardes') rendre(); return; }
  if (s.runner !== r.id) { s.d = null; s.runner = r.id; s.erreur = null; if (S.onglet === 'sauvegardes') rendre(); }
  try { s.d = await rpc('sauvegardes.lister', { runner: r.id }); s.erreur = null; }
  catch (e) { s.erreur = e.message; }
  if (S.onglet === 'sauvegardes') rendre();
}

// Le chargement d'un onglet passe par charger() : on y ajoute le nôtre (arrivée sur l'onglet, changement de runner).
const chargerAvantSauv = window.charger;
window.charger = o => o === 'sauvegardes' ? chargerSauvegardes() : chargerAvantSauv(o);

sur('sauvegardes', () => { if (S.onglet === 'sauvegardes') chargerSauvegardes(); else if (S.sau.d) S.sau.d.perime = true; });
sur('jeu', () => {
  if (S.sau.imp) rendreImport();
  if (S.onglet === 'sauvegardes') chargerSauvegardes();
});

/* ===================== vue ===================== */
function ligneSauv(v, jeuEnCours) {
  const img = urlVignette(v.vignette);
  const vignette = img ? `<img src="${esc(img)}" alt="" loading="lazy">` : ic('fichier', 18);
  const bouton = v.actuelle
    ? `<button class="btn second petit" disabled title="C'est déjà la version actuelle du jeu.">${ic('annuler', 14)}Revenir ici</button>`
    : `<button class="btn second petit" data-a="sauvRestaurer" data-id="${esc(v.id)}" data-k="sv-r-${esc(v.id)}" ${jeuEnCours ? 'disabled title="Ferme le jeu pour revenir à cette sauvegarde."' : ''}>${ic('annuler', 14)}Revenir ici</button>`;
  return `<div class="ligne-sauv">
    <span class="vignette${img ? '' : ' sans'}">${vignette}</span>
    <span class="txt"><span class="nom">${esc(v.titre)}${v.actuelle ? '<span class="marque"><span class="point ok"></span>Dans le jeu</span>' : ''}</span>
      <span class="sous num">${esc(dateJeu(v.enregistreLe))} · ${esc(ilYa(v.enregistreLe))} · ${esc(tailleSauv(v.taille))}</span></span>
    <span class="origine">${esc(SOURCES_SAUV[v.source] || SOURCES_SAUV.game)}</span>
    <span class="actions">
      <button class="btn discret petit epingle" data-a="sauvEpingler" data-id="${esc(v.id)}" data-k="sv-p-${esc(v.id)}" aria-pressed="${!!v.epingle}"
        title="${v.epingle ? 'Désépingler' : 'Épingler'}" aria-label="${v.epingle ? 'Désépingler' : 'Épingler'}">${ic('epingle', 16)}</button>
      <button class="btn discret petit" data-a="sauvGarder" data-id="${esc(v.id)}" data-k="sv-g-${esc(v.id)}" title="Garder une copie pour partir de cette sauvegarde à chaque banc de test">Garder pour les bancs</button>
      ${bouton}
    </span>
  </div>`;
}

const TITRES_GENRE = { auto: 'Sauvegarde automatique', profil: 'Profil', reglages: 'Réglages du jeu', autre: 'Autre' };

function groupeSauv(e, jeuEnCours) {
  const ouvert = S.sau.ouverts.has(e.conteneur);
  const v = ouvert ? e.versions : e.versions.slice(0, VISIBLES_PAR_EMPLACEMENT);
  const reste = e.versions.length - VISIBLES_PAR_EMPLACEMENT;
  const titre = TITRES_GENRE[e.genre] || e.titre;
  return `<section class="sauv-groupe">
    <div class="sauv-entete"><h2>${esc(titre)}</h2><span class="compte">${esc(plur(e.versions.length, 'version'))}</span></div>
    ${v.map(x => ligneSauv(x, jeuEnCours)).join('')}
    ${reste > 0 ? `<button class="btn discret petit sauv-plus" data-a="sauvPlus" data-c="${esc(e.conteneur)}" data-k="sv-plus-${esc(e.conteneur)}">${ouvert ? 'Réduire la liste' : `Afficher les ${reste} autres versions`}</button>` : ''}
  </section>`;
}

function reglagesSauv(g) {
  // L'assistant de sauvegarde du runner (sauvegarde rapide, rappel) a été retiré : plus de réglages ici.
  return '';
  const r = g.reglages;
  // T2's Daddy : réglages écrits dans son launcher.ini, comme l'onglet Réglages et le menu du jeu ; fermés pendant la partie.
  const fige = g.t2 && g.jeuEnCours ? 'disabled' : '';
  const minutes = r.minutes === 0 ? 'Jamais' : `${r.minutes} min`;
  return `<div class="titre-section">Assistant dans le jeu</div>
    <div class="reglage">
      <div><div class="nom">Assistant de sauvegarde</div>
        <div class="desc">Un combo sur la manette ou une touche du clavier demande une sauvegarde au jeu, et il t'en propose une si tu n'en as pas fait depuis un moment. Pris en compte au prochain lancement du jeu.</div></div>
      <div class="ctrl"><span class="segments" role="group" aria-label="Assistant de sauvegarde">
        <button data-a="sauvAssistant" data-v="1" data-k="sv-as-1" aria-pressed="${r.assistant}" ${fige}>Activé</button>
        <button data-a="sauvAssistant" data-v="0" data-k="sv-as-0" aria-pressed="${!r.assistant}" ${fige}>Désactivé</button></span></div>
    </div>
    <div class="reglage ${r.assistant ? '' : 'verrou'}">
      <div><div class="nom">Proposition de sauvegarde</div>
        <div class="desc">Au bout de combien de temps sans sauvegarde le jeu te propose d'en faire une.</div></div>
      <div class="ctrl"><button class="liste" data-a="sauvMinutes" data-k="sv-min" ${r.assistant && !fige ? '' : 'disabled'}><span>${esc(minutes)}</span>${ic('bas', 14)}</button></div>
    </div>
    <p class="aide combo"><span>Combo manette : LB + RB + croix bas (1 s)</span><span class="sep">·</span><span>Clavier :</span><kbd>${esc(r.touche)}</kbd></p>
    ${g.t2 ? `<p class="aide">Ces réglages sont les mêmes que dans l'onglet Réglages et dans le menu du jeu${g.jeuEnCours ? ' ; ils se changent jeu fermé' : ''}.</p>` : ''}`;
}

function vueSauvegardes() {
  const s = S.sau;
  const d = s.d;
  let tete = '';
  let corps;
  if (s.erreur && !d?.emplacements) {
    corps = `${vide('Impossible de lire les sauvegardes', s.erreur)}<button class="btn second" data-a="sauvRecharger" data-k="sv-re">Réessayer</button>`;
  } else if (!d) {
    corps = `<div class="sauv-attente" aria-busy="true">${'<div class="ligne-sauv"><span class="vignette sans"></span><span class="txt"><span class="bloc l1"></span><span class="bloc l2"></span></span></div>'.repeat(4)}</div>`;
  } else if (d.etat === 'sans-runner') {
    corps = vide('Aucun runner', 'Ajoute un runner dans l\'onglet Runners : ses sauvegardes apparaîtront ici.');
  } else if (d.etat === 'sans-donnees') {
    corps = vide('Dossier de sauvegardes introuvable', 'Ce runner n\'indique pas où il range les sauvegardes du jeu. Un runner de type LARP les range dans son dossier « data ».');
  } else {
    const derniere = d.derniere ? `Dernière sauvegarde ${ilYa(d.derniere.enregistreLe)}` : 'Aucune sauvegarde dans le coffre pour l\'instant';
    tete = `<div class="meta" style="text-align:left;margin-top:2px">${esc(derniere)}</div>`;
    const bandeau = d.jeuEnCours
      ? `<div class="bandeau">${ic('cadenas', 16)}<span>Le jeu tourne. Tu peux consulter le coffre, mais « Revenir ici » reste grisé jusqu'à sa fermeture.</span></div>` : '';
    const liste = d.emplacements.length
      ? d.emplacements.map(e => groupeSauv(e, d.jeuEnCours)).join('')
      : vide('Aucune sauvegarde pour l\'instant', 'Le coffre copie chaque sauvegarde du jeu dès qu\'elle apparaît, pendant ta partie et à sa fermeture. Tu peux aussi importer celles d\'un autre runner.');
    corps = `${bandeau}${reglagesSauv(d)}<div class="titre-section">Mes sauvegardes</div>${liste}`;
  }
  return `<section class="page">
    <div class="page-tete"><div><h1>Sauvegardes</h1>${tete}</div>
      <div class="boutons"><button class="btn second" data-a="sauvImporter" data-k="sv-imp" ${d && d.etat === 'ok' ? '' : 'disabled'}>${ic('importer', 16)}Importer depuis un autre runner</button></div></div>
    <div class="page-corps seul"><div class="colonne"><div class="defile" data-defile="sauvegardes">${corps}</div></div></div>
  </section>`;
}

/* ===================== actions ===================== */
Object.assign(ACTIONS, {
  sauvRecharger: () => chargerSauvegardes(),
  sauvPlus: el => {
    const c = el.dataset.c;
    if (S.sau.ouverts.has(c)) S.sau.ouverts.delete(c); else S.sau.ouverts.add(c);
    rendre();
  },
  sauvAssistant: el => essayer(async () => {
    const actif = el.dataset.v === '1';
    if (S.sau.d.reglages.assistant === actif) return;
    S.sau.d.reglages = await rpc('sauvegardes.reglages', { runner: ra()?.id, assistant: actif });
    rendre();
  }),
  sauvMinutes: el => ouvrirMenu(el, MINUTES_PROPOSITION.map(m => ({ l: m === 0 ? 'Jamais' : `${m} min`, m, coche: m === S.sau.d.reglages.minutes })), it =>
    essayer(async () => {
      S.sau.d.reglages = await rpc('sauvegardes.reglages', { runner: ra()?.id, minutes: it.m });
      rendre();
    })),
  sauvEpingler: el => essayer(async () => {
    const v = trouverVersion(el.dataset.id);
    if (!v) return;
    const epingle = !v.epingle;
    await rpc('sauvegardes.epingler', { runner: ra().id, id: v.id, epingle });
    for (const e of S.sau.d.emplacements) for (const x of e.versions) if (x.id === v.id) x.epingle = epingle;
    rendre();
    toast(epingle ? 'Épinglée : cette version ne sera jamais effacée du coffre.' : 'Désépinglée.', 'ok');
  }),
  sauvRestaurer: async el => {
    const v = trouverVersion(el.dataset.id);
    if (!v) return;
    const r = await dialogue({
      titre: 'Revenir à cette sauvegarde ?',
      html: `<div class="recap-sauv"><strong>${esc(v.titre)}</strong><span class="num">${esc(dateJeu(v.enregistreLe))} · ${esc(ilYa(v.enregistreLe))}</span></div>
        <p>Elle remplace la sauvegarde actuelle de cet emplacement. La version actuelle est déjà gardée dans le coffre : tu pourras y revenir.</p>
        <p>Le jeu doit rester fermé pendant l'opération.</p>`,
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Revenir ici', cls: 'principal', v: 'ok' }],
    });
    if (!r) return;
    essayer(async () => {
      await rpc('sauvegardes.restaurer', { runner: ra().id, id: v.id });
      toast('Sauvegarde restaurée. Lance le jeu pour reprendre à ce moment-là.', 'ok');
      await chargerSauvegardes();
    });
  },
  sauvGarder: async el => {
    const v = trouverVersion(el.dataset.id);
    if (!v) return;
    const r = await dialogue({
      titre: 'Garder pour les bancs',
      texte: 'Une copie de cette sauvegarde est rangée à part : tous les bancs de test pourront partir de là, même si tu continues à jouer. Elle apparaît dans l\'onglet Tests, « Sauvegarde de départ ».',
      html: `<div class="formulaire"><label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${esc(v.titre)}"></label></div>`,
      boutons: [{ l: 'Annuler' }, { l: 'Garder', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      await rpc('sauvegardes.garder', { runner: ra().id, id: v.id, nom: (r.champs?.nom || '').trim() || v.titre });
      toast('Sauvegarde gardée pour les bancs.', 'ok');
    });
  },
  sauvImporter: () => importerOuvrir({ mode: 'auto' }),
});

/* ===================== import ===================== */
function etatImportTexte(i) {
  return ETATS_IMPORT[i] || i;
}

function corpsImport(i) {
  const jeu = S.jeu.enCours;
  if (i.etat === 'recherche') return `<div class="vide-import" aria-busy="true"><span class="point attente"></span><span>Recherche des sauvegardes…</span></div>
    <p class="aide">Lecture seule : rien n'est modifié dans les dossiers d'origine.</p>`;
  if (i.etat === 'import') return `<div class="vide-import" aria-busy="true"><span class="point attente"></span><span>Import en cours…</span></div>`;
  if (i.etat === 'erreur') return vide('Import impossible', i.erreur || '');
  if (i.etat === 'vide') return vide('Aucune sauvegarde trouvée', 'Le launcher a cherché dans les dossiers connus des runners et dans tes dossiers de jeux. Tu peux choisir toi-même un dossier ou un fichier .zip.');
  if (i.etat === 'fini') {
    const r = i.resultat;
    const n = r.importees.length;
    return `<p class="lead">${esc(n ? plur(n, 'sauvegarde importée', 'sauvegardes importées') : 'Rien n\'a été importé.')}</p>
      ${r.stockage ? `<p class="aide">${esc(plur(r.stockage, 'fichier de stockage copié', 'fichiers de stockage copiés'))}.</p>` : ''}
      ${r.echecs.length ? `<div class="liste-echecs">${r.echecs.map(x => `<div class="ligne-echec"><span class="point err"></span><span><strong>${esc(x.titre || x.conteneur)}</strong> ${esc(x.erreur)}</span></div>`).join('')}</div>` : ''}
      <p class="aide">Avant l'import, tes sauvegardes d'avant ont été copiées dans le coffre. Lance le jeu pour reprendre.</p>`;
  }
  const a = i.a;
  const lignes = a.elements.map(x => `<label class="ligne-imp">
      <input type="checkbox" data-id="${esc(x.id)}" data-k="imp-${esc(x.id)}" ${i.coches.has(x.id) ? 'checked' : ''}>
      <span class="txt"><span class="nom">${esc(x.titre)}</span>
        <span class="sous num">${esc(dateJeu(x.enregistreLe))} · ${esc(tailleSauv(x.taille))} · ${esc(x.sourceLibelle)}</span></span>
      <span class="etat-imp ${x.etat === 'nouveau' || x.etat === 'plusrecent' ? 'fort' : ''}">${esc(etatImportTexte(x.etat))}</span>
    </label>`).join('');
  return `<p class="aide lead-imp">${i.premier ? 'Le launcher a trouvé des sauvegardes d\'autres runners sur ce PC. ' : ''}Rien n'est modifié dans les dossiers d'origine. Avant l'import, tes sauvegardes actuelles sont copiées dans le coffre.</p>
    <div class="liste-imp">${lignes}</div>
    ${a.stockage ? `<label class="case-a-cocher"><input type="checkbox" data-opt="stockage" ${i.stockage ? 'checked' : ''}><span>Copier aussi les fichiers de stockage manquants<span class="sous"> · ceux qui existent déjà ne sont jamais remplacés</span></span></label>` : ''}
    ${jeu ? `<div class="bandeau">${ic('cadenas', 16)}<span>Le jeu tourne : ferme-le pour importer.</span></div>` : ''}`;
}

function rendreImport() {
  const i = S.sau.imp;
  const c = $('#couche');
  if (!i || !c) return;
  const n = i.coches.size;
  const occupe = i.etat === 'recherche' || i.etat === 'import';
  const liste = i.etat === 'liste';
  const boutons = i.etat === 'fini'
    ? `<button class="btn principal" data-imp="fermer" data-k="imp-fin">Terminé</button>`
    : `<button class="btn discret petit" data-imp="dossier" data-k="imp-dos" ${occupe ? 'disabled' : ''}>Autre dossier…</button>
       <button class="btn discret petit" data-imp="zip" data-k="imp-zip" ${occupe ? 'disabled' : ''}>Fichier .zip…</button>
       <span class="espace"></span>
       <button class="btn discret" data-imp="fermer" data-k="imp-ann">${i.premier ? 'Plus tard' : 'Annuler'}</button>
       ${liste ? `<button class="btn principal" data-imp="valider" data-k="imp-ok" ${n === 0 || S.jeu.enCours ? 'disabled' : ''}>${n === 0 ? 'Importer' : n === 1 ? 'Importer 1 sauvegarde' : `Importer ${n} sauvegardes`}</button>` : ''}`;
  const hautListe = $(".liste-imp", c)?.scrollTop || 0;
  const actif = document.activeElement && document.activeElement.dataset ? document.activeElement.dataset.k : null;
  c.innerHTML = `<div class="voile"><div class="dialogue import" role="dialog" aria-modal="true" aria-label="Importer des sauvegardes">
    <h2>${i.premier ? 'Sauvegardes trouvées sur ce PC' : 'Importer des sauvegardes'}</h2>
    ${corpsImport(i)}
    <div class="boutons boutons-imp">${boutons}</div>
  </div></div>`;
  const voile = c.firstElementChild;
  if (c.dataset.imp === "1") { voile.style.animation = "none"; voile.firstElementChild.style.animation = "none"; }   // pas de fondu à chaque mise à jour
  c.dataset.imp = "1";
  voile.addEventListener('mousedown', e => { if (e.target === voile && !occupe) fermerCouche(null); });
  const zone = $('.liste-imp', c);
  if (zone) zone.scrollTop = hautListe;
  const el = actif ? c.querySelector(`[data-k="${CSS.escape(actif)}"]`) : null;
  if (el && !el.disabled) el.focus({ preventScroll: true });
  else if (!actif) { const p = $('.btn.principal:not([disabled])', c) || $('button:not([disabled])', c); if (p) p.focus({ preventScroll: true }); }
}

async function lancerApercuImport(mode) {
  const i = S.sau.imp;
  if (!i) return;
  const avant = i.etat;
  i.etat = 'recherche';
  i.erreur = null;
  rendreImport();
  try {
    const a = mode === 'auto'
      ? await rpc('sauvegardes.apercu', { runner: ra().id })
      : await rpc('sauvegardes.parcourir', { runner: ra().id, mode });
    if (S.sau.imp !== i) return;
    if (a == null) i.etat = avant === 'recherche' ? 'vide' : avant;       // choix annulé
    else {
      i.a = a;
      i.coches = new Set(a.elements.filter(x => x.coche).map(x => x.id));
      i.etat = a.elements.length ? 'liste' : 'vide';
    }
  } catch (e) {
    if (S.sau.imp !== i) return;
    i.etat = i.a ? 'liste' : 'erreur';
    i.erreur = e.message;
    if (i.a) toast(e.message, 'err');
  }
  rendreImport();
}

async function validerImport() {
  const i = S.sau.imp;
  if (!i || !i.coches.size) return;
  i.etat = 'import';
  rendreImport();
  try {
    i.resultat = await rpc('sauvegardes.importer', { runner: ra().id, apercu: i.a.id, ids: [...i.coches], stockage: !!i.a.stockage && i.stockage });
    i.etat = 'fini';
    chargerSauvegardes();
  } catch (e) {
    i.etat = 'liste';
    toast(e.message, 'err');
  }
  rendreImport();
}

function importerOuvrir({ mode = 'auto', premier = false, apercu = null } = {}) {
  fermerCouche();
  const c = $('#couche');
  const i = { etat: apercu ? 'liste' : 'recherche', a: apercu, premier, coches: new Set(), stockage: true, erreur: null, resultat: null };
  if (apercu) i.coches = new Set(apercu.elements.filter(x => x.coche).map(x => x.id));
  S.sau.imp = i;
  surFermeture = () => {
    c.onclick = null; c.onchange = null; delete c.dataset.imp;
    S.sau.imp = null;
    rpc('sauvegardes.oublier').catch(() => { });
  };
  c.onclick = e => {
    const b = e.target.closest('[data-imp]');
    if (!b || b.disabled || !S.sau.imp) return;
    switch (b.dataset.imp) {
      case 'fermer': fermerCouche(null); break;
      case 'dossier': lancerApercuImport('dossier'); break;
      case 'zip': lancerApercuImport('zip'); break;
      case 'valider': validerImport(); break;
    }
  };
  c.onchange = e => {
    const el = e.target;
    const imp = S.sau.imp;
    if (!imp || el.type !== 'checkbox') return;
    if (el.dataset.opt === 'stockage') imp.stockage = el.checked;
    else if (el.checked) imp.coches.add(el.dataset.id); else imp.coches.delete(el.dataset.id);
    rendreImport();
  };
  rendreImport();
  if (!apercu) lancerApercuImport(mode);
}

/* ===================== premier lancement ===================== */
// Une seule fois : si des sauvegardes existent ailleurs et que ce runner n'en a pas (ou de plus anciennes), on les propose.
(function proposerAuPremierLancement() {
  const t = setInterval(() => {
    if (!S.init) return;
    clearInterval(t);
    if (!S.init.accueilli || !ra()) return;
    setTimeout(async () => {
      try {
        const a = await rpc('sauvegardes.premierLancement');
        if (a && !$('#couche').firstElementChild) importerOuvrir({ apercu: a, premier: true });
      } catch { /* sans importance : le bouton de l'onglet reste disponible */ }
    }, 4000);
  }, 400);
})();
