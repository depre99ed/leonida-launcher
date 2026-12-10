'use strict';
/* Onglet Tests : tests automatiques (le launcher lance le jeu, mesure, capture, compare).
   Vues : liste des tests · nouveau test · résultat d'un test. Chargé après app.js. */

// Couleurs des variantes (identité seulement, ordre fixe, validé pour fond sombre et daltonisme).
const SERIES = ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef', '#9c9c9c'];
const couleur = i => SERIES[i % SERIES.length];
const indexVariante = id => Math.max(0, String(id || 'A').charCodeAt(0) - 65);

const TYPES_TEST = [
  { id: 'runners', titre: 'Runner contre runner', sous: 'Mêmes réglages, deux runners ou plus' },
  { id: 'configs', titre: 'Config contre config', sous: 'Même runner, plusieurs configs' },
  { id: 'reglage', titre: 'Un réglage A / B', sous: 'Une seule valeur change' },
  { id: 'balayage', titre: 'Balayage d\'un réglage', sous: 'Toutes les valeurs d\'un réglage' },
];

Object.assign(S.tst, {
  vue: 'liste', liste: null, options: null, res: null, banc: null, regs: null, regsRunner: null,
  f: { type: 'runners', runners: [], sauvegarde: null, runner: null, presets: [], reglage: null, a: null, b: null, passages: 2, depart: '' },
  departs: null,
  cmp: { a: 'A', b: 'B', phase: 'immobile', pos: 50, reel: false, comp: 'immobile' },
});

/* ===================== données ===================== */
async function chargerTests() {
  const [liste, options] = await Promise.all([rpc('tests.lister'), rpc('tests.options')]);
  S.tst.liste = liste;
  S.tst.options = options;
  const f = S.tst.f;
  const testables = options.runners.filter(r => r.testable);
  if (!f.runner || !testables.some(r => r.id === f.runner)) f.runner = (testables.find(r => r.id === options.actif) || testables[0])?.id || null;
  if (!f.sauvegarde || !testables.some(r => r.id === f.sauvegarde)) f.sauvegarde = f.runner;
  if (!f.runners.length) {
    const premier = testables.find(r => r.id === options.actif) || testables[0];
    f.runners = [premier, ...testables.filter(r => r !== premier)].slice(0, 2).filter(Boolean).map(r => r.id);
  }
  if (S.onglet === 'tests') rendre();
}

async function chargerReglagesTest(runnerId) {
  if (!runnerId || S.tst.regsRunner === runnerId) return;
  const v = await rpc('reglages.lire', { runner: runnerId });
  const tous = new Map();
  for (const fi of v.fichiers || [])
    for (const se of fi.sections || [])
      for (const r of se.reglages || [])
        if ((r.options || []).length >= 2) tous.set(`${fi.id}|${r.cle}`, { k: `${fi.id}|${r.cle}`, fichier: fi.id, cle: r.cle, nom: r.nom || r.cle, section: se.nom, valeur: r.valeur, options: r.options });
  // Les réglages essentiels (image, qualité…) d'abord, puis tout le reste.
  const l = [];
  for (const g of v.essentiels || [])
    for (const ref of g.reglages || []) {
      const x = tous.get(`${ref.fichier}|${ref.cle}`);
      if (x) { l.push({ ...x, section: g.titre, essentiel: true }); tous.delete(x.k); }
    }
  S.tst.regs = [...l, ...tous.values()];
  S.tst.regsRunner = runnerId;
  if (S.onglet === 'tests') rendre();
}

async function ouvrirResultat(id) {
  S.tst.vue = 'resultat';
  S.tst.res = null;
  rendre(true);
  S.tst.res = await rpc('tests.lire', { id });
  const v = S.tst.res.variantes || [];
  S.tst.cmp.a = v[0]?.id || 'A';
  S.tst.cmp.b = (v.find(x => x.id === S.tst.res.verdict?.gagnant && x.id !== S.tst.cmp.a) || v[1] || v[0])?.id || 'A';
  if (S.onglet === 'tests') rendre();
}

/* ===================== vue ===================== */
function vueTests() {
  if (S.tst.vue === 'nouveau') return vueNouveauTest();
  if (S.tst.vue === 'resultat') return vueResultat();
  const pc = S.init?.pc || {};
  const infosPc = [pc.gpu, pc.vramGo && `${pc.vramGo} Go`, pc.cpu, pc.ramGo && `${pc.ramGo} Go de RAM`].filter(Boolean).join(' · ');
  const L = S.tst.liste;
  const occupe = !!S.tst.banc || S.jeu.enCours;
  let corps;
  if (!L) corps = '<div class="vide">Lecture…</div>';
  else if (!L.length) corps = vide('Aucun test pour l\'instant', 'Un test lance le jeu tout seul, mesure chaque variante au même endroit, capture l\'image et compare. Tu n\'as rien à faire.');
  else corps = `<div class="liste-tests">${L.map(ligneTest).join('')}</div>`;
  return `<section class="page">
    <div class="page-tete"><div><h1>Tests</h1><div class="meta" style="text-align:left;margin-top:2px">${esc(infosPc)}</div></div>
      <div class="boutons">
        <button class="btn second" data-a="testAuto" data-k="ta" ${occupe ? 'disabled' : ''}>Trouver les meilleurs réglages</button>
        <button class="btn principal" data-a="nouveauTest" data-k="nt" ${occupe ? 'disabled' : ''}>Nouveau test</button>
      </div></div>
    <div class="page-corps seul"><div class="colonne"><div class="defile" data-defile="tests">
      <div id="bloc-banc">${blocBanc()}</div>
      ${L && L.length ? '<div class="titre-section">Tests précédents</div>' : ''}
      ${corps}
    </div></div></div>
  </section>`;
}

function ligneTest(t) {
  const etat = { encours: ['attente', 'En cours'], annule: ['', 'Annulé'], echec: ['err', 'Échec'] }[t.etat];
  const vignette = t.vignette ? `<img src="${MEDIA}/tests/${esc(t.id)}/${esc(t.vignette)}" alt="" loading="lazy">` : '<span></span>';
  return `<button class="ligne-test" data-a="voirTest" data-id="${esc(t.id)}" data-k="t-${esc(t.id)}">
    <span class="vignette">${vignette}</span>
    <span class="txt"><span class="nom">${esc(t.nom)}</span>
      <span class="sous">${esc(quand(t.date))} · ${esc(TYPES_TEST.find(x => x.id === t.type)?.titre || (t.type === 'auto' ? 'Meilleurs réglages' : ''))}</span></span>
    <span class="verdict-court">${etat ? `<span class="etat"><span class="point ${etat[0]}"></span>${etat[1]}</span>` : ''}${esc(t.verdict || '')}</span>
  </button>`;
}

function blocBanc() {
  const b = S.tst.banc;
  if (!b) return '';
  const m = /Essai (\d+) sur (\d+)/.exec(b.texte || '');
  let pct = 2;
  if (m) {
    const n = +m[1], total = +m[2];
    const phase = b.plus && b.plus.total ? (1 - b.plus.reste / b.plus.total) : 0;
    pct = ((n - 1) + Math.min(.95, phase * .8 + (/marchant/.test(b.texte) ? .5 : 0))) / total * 100;
  }
  const p = b.plus || {};
  const chiffres = p.fps != null ? rangee([
    [p.fps, 'fps', 'de base', p.fps < 30],
    [p.gpu ?? '—', p.gpu != null ? '%' : '', 'GPU'],
    [p.cpu != null ? nf0.format(p.cpu) : '—', p.cpu != null ? '%' : '', 'Processeur'],
  ]) : '';
  return `<div class="banc">
    <div class="banc-tete"><span class="etat-jeu"><span class="point attente"></span>Test en cours</span>
      <button class="btn second petit" data-a="annulerTest" data-k="at">Annuler le test</button></div>
    <div class="banc-etape">${esc(b.texte || 'Préparation')}</div>
    <div class="progression"><div class="piste"><div class="rempli" style="width:${pct.toFixed(1)}%"></div></div></div>
    ${chiffres}
    <p class="banc-note">${p.devant === false ? '<span class="point err"></span> Le jeu n\'est plus au premier plan : clique dans sa fenêtre pour que le test continue.' : 'Le jeu s\'ouvre et se ferme tout seul. Ne touche ni au clavier ni à la souris jusqu\'à la fin.'}</p>
  </div>`;
}

/* ---------- sauvegarde de départ ---------- */
const dateDepart = iso => iso ? new Date(iso).toLocaleString(LOCALE, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) : '';
const sourceDepart = () => S.tst.f.type === 'runners' ? S.tst.f.sauvegarde : S.tst.f.runner;
const departsPrets = () => S.tst.departs && S.tst.departs.runner === sourceDepart() && S.tst.departs.data ? S.tst.departs.data : null;

async function chargerDeparts() {
  const src = sourceDepart();
  if (!src || (S.tst.departs && S.tst.departs.runner === src)) return;
  S.tst.departs = { runner: src, data: null };
  let data = { emplacements: [], gardees: [] };
  try { data = await rpc('tests.departs', { runner: src }); } catch { /* liste vide : « la plus récente » reste possible */ }
  if (S.tst.departs && S.tst.departs.runner === src) S.tst.departs.data = data;
  const f = S.tst.f;
  if (f.depart && ![...data.emplacements, ...data.gardees].some(x => x.id === f.depart)) f.depart = '';
  if (S.onglet === 'tests') rendre();
}

function departChoisi() {
  const d = departsPrets();
  const id = S.tst.f.depart;
  if (!id || !d) return null;
  return d.emplacements.find(x => x.id === id) || d.gardees.find(x => x.id === id) || null;
}

function libelleDepart() {
  const x = departChoisi();
  if (!x) return 'La plus récente (comme avant)';
  return x.nom ? x.nom : x.titre;
}

function champDepart() {
  const f = S.tst.f;
  essayer(chargerDeparts);
  const x = departChoisi();
  const gardee = !!(x && x.nom);
  const actions = x ? `<div class="boutons-champ">${gardee
    ? `<button class="btn discret petit" data-a="oublierDepart" data-k="dp-o">Retirer des sauvegardes gardées</button>`
    : `<button class="btn discret petit" data-a="garderDepart" data-k="dp-g" ${S.jeu.enCours ? 'disabled' : ''}>Garder pour les bancs</button>`}</div>` : '';
  return champ('Sauvegarde de départ',
    `<button class="liste large" data-a="listeDepart" data-k="ld" ${departsPrets() ? '' : 'disabled'}><span>${esc(libelleDepart())}</span>${ic('bas', 14)}</button>${actions}`,
    'Tous les essais partent de la même sauvegarde : la copie du test ne garde que celle-ci, pour que le jeu la charge forcément. Tes vraies sauvegardes ne sont jamais touchées.');
}

/* ---------- nouveau test ---------- */
function vueNouveauTest() {
  const o = S.tst.options;
  const f = S.tst.f;
  const nav = TYPES_TEST.map(t => `<button data-a="typeTest" data-t="${t.id}" data-k="tt-${t.id}" aria-current="${f.type === t.id}">
      <span><span style="display:block">${t.titre}</span><span class="sous-nav-sous">${t.sous}</span></span></button>`).join('');
  return `<section class="page">
    <div class="page-tete"><div class="titre-retour"><button class="btn discret petit" data-a="testsListe" data-k="tl">${ic('retour', 14)}Tests</button><h1>Nouveau test</h1></div></div>
    <div class="page-corps large">
      <div class="colonne"><nav class="sous-nav sous-nav-haute">${nav}</nav></div>
      <div class="colonne"><div class="defile" data-defile="nouveau">${o ? formulaireTest() : '<div class="vide">Lecture…</div>'}</div></div>
    </div>
  </section>`;
}

const runnerOpt = id => S.tst.options?.runners.find(r => r.id === id);
const nomRunnerOpt = r => !r ? '—' : (r.version && !r.nom.includes(r.version) ? `${r.nom} ${r.version}` : r.nom);

function choix(id, coche, libelle, sous, desactive, action, extra = '') {
  return `<button class="choix" role="checkbox" aria-checked="${coche}" data-a="${action}" data-id="${esc(id)}" ${extra} data-k="c-${action}-${esc(id)}" ${desactive ? 'disabled' : ''}>
    <span class="case">${coche ? ic('coche', 12) : ''}</span><span class="txt">${esc(libelle)}${sous ? `<span class="sous"> · ${esc(sous)}</span>` : ''}</span></button>`;
}

function champ(titre, contenu, aide) {
  return `<div class="champ-test"><div class="titre-champ">${titre}</div>${contenu}${aide ? `<p class="aide">${aide}</p>` : ''}</div>`;
}

// Variantes que le formulaire va produire (et raison si on ne peut pas lancer).
function variantesFormulaire() {
  const f = S.tst.f;
  const o = S.tst.options;
  if (!o) return { v: [], raison: '' };
  if (f.type === 'runners') {
    const v = f.runners.filter(id => runnerOpt(id)?.testable).map(id => ({ runner: id, etiquette: nomRunnerOpt(runnerOpt(id)) }));
    return { v, raison: v.length < 2 ? 'Choisis au moins deux runners.' : '' };
  }
  const r = runnerOpt(f.runner);
  if (!r) return { v: [], raison: 'Aucun runner testable.' };
  if (f.type === 'configs') {
    const v = f.presets.map(id => id === '' ? { runner: r.id, etiquette: 'Réglages actuels' }
      : { runner: r.id, preset: id, etiquette: r.presets.find(p => p.id === id)?.nom || id });
    return { v, raison: v.length < 2 ? 'Choisis au moins deux configs.' : '' };
  }
  const reg = (S.tst.regs || []).find(x => x.k === f.reglage);
  if (!reg) return { v: [], raison: 'Choisis un réglage.' };
  const lib = val => reg.options.find(o => o.v === val)?.l || val;
  const variante = val => ({ runner: r.id, etiquette: `${reg.nom} : ${lib(val)}`, changements: [{ fichier: reg.fichier, cle: reg.cle, valeur: val }] });
  if (f.type === 'reglage') {
    if (f.a == null || f.b == null) return { v: [], raison: 'Choisis les deux valeurs.' };
    if (f.a === f.b) return { v: [], raison: 'Les deux valeurs sont identiques.' };
    return { v: [variante(f.a), variante(f.b)], raison: '' };
  }
  const vals = reg.options.map(o => o.v).slice(0, 8);
  return { v: vals.map(variante), raison: vals.length < 2 ? 'Ce réglage n\'a pas assez de valeurs.' : '' };
}

function formulaireTest() {
  const o = S.tst.options;
  const f = S.tst.f;
  const testables = o.runners.filter(r => r.testable);
  if (!testables.length) return vide('Aucun runner testable', 'Les tests automatiques ont besoin d\'un runner LARP (ou dérivé, comme Causeway) installé.');
  let h = '';
  if (f.type === 'runners') {
    h += champ('Runners à comparer', `<div class="choix-liste">${o.runners.map(r =>
      choix(r.id, f.runners.includes(r.id), nomRunnerOpt(r), r.testable ? '' : (r.raison || 'moteur introuvable'), !r.testable, 'cocherRunner')).join('')}</div>`);
    h += champ('Réglages du jeu et sauvegarde',
      `<button class="liste" data-a="listeSauvegarde" data-k="ls"><span>${esc(nomRunnerOpt(runnerOpt(f.sauvegarde)))}</span>${ic('bas', 14)}</button>`,
      'Tous les runners jouent avec exactement les mêmes réglages du jeu, depuis une copie de cette sauvegarde. Ta vraie sauvegarde n\'est jamais touchée.');
  } else {
    h += champ('Runner', `<button class="liste" data-a="listeRunnerTest" data-k="lr"><span>${esc(nomRunnerOpt(runnerOpt(f.runner)))}</span>${ic('bas', 14)}</button>`);
    const r = runnerOpt(f.runner);
    if (f.type === 'configs') {
      const items = [{ id: '', nom: 'Réglages actuels', sous: 'tels qu\'ils sont maintenant' }, ...(r?.presets || []).map(p => ({ id: p.id, nom: p.nom, sous: p.type === 'profil' ? 'profil prêt' : 'ta config' }))];
      h += champ('Configs à comparer', `<div class="choix-liste">${items.map(p => choix(p.id, f.presets.includes(p.id), p.nom, p.sous, false, 'cocherPreset')).join('')}</div>`,
        'Chaque config est posée sur une copie de tes réglages : les vrais ne changent pas.');
    } else {
      if (S.tst.regsRunner !== f.runner) { essayer(() => chargerReglagesTest(f.runner)); h += '<div class="vide">Lecture des réglages…</div>'; }
      else {
        const reg = (S.tst.regs || []).find(x => x.k === f.reglage);
        h += champ('Réglage', `<button class="liste large" data-a="listeReglageTest" data-k="lg"><span>${esc(reg ? reg.nom : 'Choisir…')}</span>${ic('bas', 14)}</button>`,
          reg ? `Valeur actuelle : ${esc(reg.options.find(x => x.v === reg.valeur)?.l || reg.valeur || '—')}. Tout le reste reste identique.` : '');
        if (reg && f.type === 'reglage') {
          const lib = v => v == null ? 'Choisir…' : reg.options.find(x => x.v === v)?.l || v;
          h += champ('Valeurs comparées', `<div class="ligne-ctrl">
            <span class="lettre" style="--c:${couleur(0)}">A</span><button class="liste" data-a="listeValeur" data-quoi="a" data-k="lva"><span>${esc(lib(f.a))}</span>${ic('bas', 14)}</button>
            <span class="lettre" style="--c:${couleur(1)}">B</span><button class="liste" data-a="listeValeur" data-quoi="b" data-k="lvb"><span>${esc(lib(f.b))}</span>${ic('bas', 14)}</button></div>`);
        } else if (reg) {
          h += champ('Valeurs testées', `<div class="valeurs-balayage">${reg.options.slice(0, 8).map((x, i) =>
            `<span><span class="lettre" style="--c:${couleur(i)}">${String.fromCharCode(65 + i)}</span>${esc(x.l)}</span>`).join('')}</div>`,
            reg.options.length > 8 ? 'Les 8 premières valeurs seulement.' : '');
        }
      }
    }
  }
  h += champDepart();
  h += champ('Précision', `<div class="segments" role="group" aria-label="Passages">${[[1, '1 passage · rapide'], [2, '2 passages · fiable'], [3, '3 passages · très fiable']].map(([n, l]) =>
    `<button data-a="passagesTest" data-n="${n}" data-k="pt-${n}" aria-pressed="${f.passages === n}">${l}</button>`).join('')}</div>`,
    'Au même endroit, deux mesures varient d\'environ ±2 fps. Avec plusieurs passages, joués en alternance (A, B, A, B), un écart se distingue du hasard.');

  const { v, raison } = variantesFormulaire();
  const essais = v.length * f.passages;
  const min = Math.round(essais * (o.secondesParEssai || 200) / 60);
  const bloque = S.jeu.enCours ? 'Ferme le jeu avant de lancer un test.' : raison;
  const recap = v.length ? `<div class="champ-test"><div class="titre-champ">Ce qui sera mesuré</div><div class="choix-liste">${v.map((x, i) => {
    const ro = runnerOpt(x.runner);
    return `<div class="choix"><span class="lettre" style="--c:${couleur(i)}">${String.fromCharCode(65 + i)}</span><span class="txt">${esc(nomRunnerOpt(ro))}${x.etiquette && x.etiquette !== nomRunnerOpt(ro) ? `<span class="sous"> · ${esc(x.etiquette)}</span>` : ''}</span></div>`;
  }).join('')}</div></div>` : '';
  const srcR = runnerOpt(sourceDepart());
  const resume = v.length && srcR ? `<p class="aide">${esc(`Sauvegarde : ${libelleDepart()} · Réglages : ceux de ${nomRunnerOpt(srcR)} pour tous`)}</p>` : '';
  h += recap.replace(/<\/div><\/div>$/, `</div>${resume}</div>`) + `<div class="lancer-test">
    <div><div class="resume-test">${essais ? `${plur(essais, 'essai')} · environ ${min} min` : '—'}</div>
      <p class="aide">${esc(bloque || `Chaque essai : chargement, ${o.dureesPhases?.immobile || 45} s immobile caméra tournée vers le décor, ${o.dureesPhases?.marche || 45} s en marchant, deux captures. Le PC doit rester libre.`)}</p></div>
    <button class="btn principal" data-a="lancerTest" data-k="lt" ${bloque ? 'disabled' : ''}>Lancer le test</button>
  </div>`;
  return h;
}

/* ---------- résultat ---------- */
function vueResultat() {
  const t = S.tst.res;
  const tete = `<div class="page-tete"><div class="titre-retour"><button class="btn discret petit" data-a="testsListe" data-k="tl">${ic('retour', 14)}Tests</button><h1>${esc(t ? t.nom : 'Résultat')}</h1></div>
    ${t ? `<div class="boutons">
      ${t.recap ? `<button class="btn second petit" data-a="copierRecap" data-quel="court" data-k="cr">Copier l'image récap</button>
        <button class="btn second petit" data-a="copierRecap" data-quel="complet" data-k="crc">Copier le récap complet</button>` : ''}
      <button class="btn discret petit" data-a="ouvrir" data-quoi="test:${esc(t.id)}" data-k="od">Ouvrir le dossier</button>
      ${t.etat !== 'encours' ? `<button class="btn discret petit" data-a="supprimerTest" data-k="st">Supprimer</button>` : ''}
    </div>` : ''}</div>`;
  if (!t) return `<section class="page">${tete}<div class="vide">Lecture…</div></section>`;
  const V = t.variantes || [];
  const meta = [quand(t.date), plur(t.passages, 'passage') + ' par variante', t.affichage, t.sauvegardeNom ? `copie de la sauvegarde de ${t.sauvegardeNom}` : '', t.departNom ? `départ : ${t.departNom}` : ''].filter(Boolean).join(' · ');
  const etat = t.etat === 'encours' ? `<div class="bandeau"><span class="point attente"></span>Test en cours : les résultats se remplissent au fil des essais.</div>`
    : t.etat === 'annule' ? `<div class="bandeau"><span class="point"></span>Test annulé : résultats partiels.</div>`
    : t.etat === 'echec' ? `<div class="bandeau"><span class="point err"></span>${esc(t.erreur || 'Le test n\'a pas abouti.')}</div>` : '';
  const verdict = t.verdict ? `<div class="verdict">${esc(t.verdict.texte)}</div>
      ${t.applique ? `<p class="aide">« ${esc(t.applique)} » a été appliquée à tes réglages (retour possible dans Réglages › Historique).</p>` : ''}
      ${(t.verdict.notes || []).length ? `<ul class="notes">${t.verdict.notes.map(n => `<li>${esc(n)}</li>`).join('')}</ul>` : ''}` : '';
  return `<section class="page">${tete}
    <div class="page-corps seul"><div class="colonne"><div class="defile" data-defile="resultat">
      <p class="meta-test">${esc(meta)}</p>
      ${etat}${verdict}
      ${legende(V)}
      <div class="titre-section">Images par seconde (de base, avant génération d'images)</div>
      ${tableauFps(V)}
      ${graphe(V)}
      <div class="titre-section">Captures</div>
      ${comparateur(t)}
      <div class="titre-section titre-avec-ctrl">Charge des composants ${segPhase('comp')}</div>
      ${tableauCharge(t)}
      ${coeurs(t)}
      ${reglagesTestes(V)}
    </div></div></div>
  </section>`;
}

const pastille = id => `<span class="lettre" style="--c:${couleur(indexVariante(id))}">${esc(id)}</span>`;

function legende(V) {
  return `<div class="legende">${V.map(v => `<span>${pastille(v.id)}${esc(v.etiquette)}${v.detail ? ` <span class="sous">${esc(v.detail)}</span>` : ''}</span>`).join('')}</div>`;
}

function tableauFps(V) {
  const c = (st, k, faible) => st ? `<td class="n${faible ? ' faible' : ''}">${st[k]}${k === 'sous30' ? ' %' : ''}</td>` : '<td class="n secondaire">—</td>';
  const ok = V.filter(v => v.immobile || v.marche);
  if (!ok.length) return `<div class="vide" style="padding:20px 0">Pas encore de mesure.</div>`;
  return `<table class="resultats"><thead><tr><th>Variante</th>
      <th class="n">Immobile</th><th class="n">5 % bas</th><th class="n">Sous 30</th>
      <th class="n">En marchant</th><th class="n">5 % bas</th><th class="n">Sous 30</th><th class="n">Chargement</th></tr></thead>
    <tbody>${V.map(v => {
      const charg = (v.passages || []).map(p => p.chargementS).filter(x => x != null);
      return `<tr><td>${pastille(v.id)} ${esc(v.etiquette)}</td>
        ${c(v.immobile, 'med', v.immobile?.med < 30)}${c(v.immobile, 'p5', v.immobile?.p5 < 30)}${c(v.immobile, 'sous30', v.immobile?.sous30 > 0)}
        ${c(v.marche, 'med', v.marche?.med < 30)}${c(v.marche, 'p5', v.marche?.p5 < 30)}${c(v.marche, 'sous30', v.marche?.sous30 > 0)}
        <td class="n secondaire">${charg.length ? `${Math.round(charg.reduce((a, b) => a + b, 0) / charg.length)} s` : '—'}</td></tr>`;
    }).join('')}</tbody></table>`;
}

// Moyenne seconde par seconde des passages réussis (une courbe par variante).
function courbe(v, phase) {
  const cles = phase === 'immobile' ? 'courbeImmobile' : 'courbeMarche';
  const l = (v.passages || []).map(p => p[cles] || []).filter(x => x.length);
  if (!l.length) return [];
  const n = Math.min(...l.map(x => x.length));
  return Array.from({ length: n }, (_, i) => l.reduce((s, x) => s + x[i], 0) / l.length);
}

function graphe(V) {
  const series = V.map(v => ({ v, imm: courbe(v, 'immobile'), mar: courbe(v, 'marche') })).filter(s => s.imm.length || s.mar.length);
  if (!series.length) return '';
  const nImm = Math.max(...series.map(s => s.imm.length)), nMar = Math.max(...series.map(s => s.mar.length));
  const n = nImm + nMar;
  const max = Math.max(40, Math.ceil(Math.max(...series.flatMap(s => [...s.imm, ...s.mar])) / 10) * 10);
  const L = 1000, H = 220, g = 34, d = 30, ht = 16, bas = 24;
  const x = i => g + (i / Math.max(1, n - 1)) * (L - g - d);
  const y = val => ht + (1 - val / max) * (H - ht - bas);
  const grille = [];
  for (let val = 0; val <= max; val += 10)
    grille.push(`<line x1="${g}" x2="${L - d}" y1="${y(val)}" y2="${y(val)}" class="${val === 30 ? 'ref30' : 'grille'}"/><text x="${g - 8}" y="${y(val) + 4}" class="axe" text-anchor="end">${val}</text>`);
  const sep = nImm && nMar ? `<line x1="${x(nImm - .5)}" x2="${x(nImm - .5)}" y1="${ht}" y2="${H - bas}" class="sep"/>` : '';
  const phases = `<text x="${g + 6}" y="${ht + 12}" class="axe">Immobile</text>${nMar ? `<text x="${x(nImm - .5) + 6}" y="${ht + 12}" class="axe">En marchant</text>` : ''}`;
  const lignes = series.map(s => {
    const pts = [...s.imm.map((val, i) => [x(i), y(val)]), ...s.mar.map((val, i) => [x(nImm + i), y(val)])];
    const c = couleur(indexVariante(s.v.id));
    const dernier = pts[pts.length - 1];
    return `<polyline points="${pts.map(p => p.map(z => z.toFixed(1)).join(',')).join(' ')}" fill="none" stroke="${c}" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>
      <text x="${(dernier[0] + 6).toFixed(1)}" y="${(dernier[1] + 4).toFixed(1)}" class="etiq-ligne">${esc(s.v.id)}</text>`;
  }).join('');
  const donnees = JSON.stringify(series.map(s => ({ id: s.v.id, nom: s.v.etiquette, c: couleur(indexVariante(s.v.id)), v: [...s.imm, ...Array(Math.max(0, nImm - s.imm.length)).fill(null), ...s.mar] })));
  return `<div class="graphe" data-n="${n}" data-imm="${nImm}" data-g="${g}" data-d="${d}" data-l="${L}" data-series='${esc(donnees)}'>
    <svg viewBox="0 0 ${L} ${H}" role="img" aria-label="Images par seconde pendant chaque phase, une courbe par variante">
      ${grille.join('')}${sep}${phases}${lignes}<line class="viseur" x1="0" x2="0" y1="${ht}" y2="${H - bas}" style="display:none"/>
    </svg>
    <div class="bulle" style="display:none"></div>
    <p class="aide">Une courbe par variante (moyenne des passages, seconde par seconde). Pointillés : 30 fps.</p>
  </div>`;
}

function segPhase(cle) {
  const v = S.tst.cmp[cle === 'comp' ? 'comp' : 'phase'];
  return `<span class="segments" role="group">${[['immobile', 'Immobile'], ['marche', 'En marchant']].map(([p, l]) =>
    `<button data-a="phaseTest" data-cle="${cle}" data-p="${p}" data-k="ph-${cle}-${p}" aria-pressed="${v === p}">${l}</button>`).join('')}</span>`;
}

function captureDe(v, phase, brute) {
  const cle = phase === 'immobile' ? (brute ? 'brutImmobile' : 'captureImmobile') : (brute ? 'brutMarche' : 'captureMarche');
  return [...(v?.passages || [])].reverse().map(p => p[cle]).find(Boolean) || null;
}

function comparateur(t) {
  const V = t.variantes || [];
  const c = S.tst.cmp;
  const va = V.find(v => v.id === c.a) || V[0], vb = V.find(v => v.id === c.b) || V[1] || V[0];
  const ia = captureDe(va, c.phase, true), ib = captureDe(vb, c.phase, true);
  const url = p => `${MEDIA}/tests/${esc(t.id)}/${esc(p)}`;
  const st = (v) => v?.[c.phase === 'immobile' ? 'immobile' : 'marche'];
  const choixVar = (quoi, v) => `<button class="liste petite" data-a="listeCmp" data-quoi="${quoi}" data-k="lc-${quoi}">${pastille(v?.id)}<span>${esc(v?.etiquette || '—')}</span>${ic('bas', 14)}</button>`;
  const ctrl = `<div class="ligne-ctrl ctrl-cmp">${segPhase('phase')}<span class="sep-ctrl"></span>
      <span class="aide-ctrl">Gauche</span>${choixVar('a', va)}<span class="aide-ctrl">Droite</span>${choixVar('b', vb)}
      <button class="btn discret petit" data-a="tailleReelle" data-k="trl" aria-pressed="${c.reel}">${c.reel ? 'Ajuster à la fenêtre' : 'Taille réelle'}</button></div>`;
  if (!ia && !ib) return ctrl + `<div class="vide" style="padding:20px 0">Pas de capture pour cette phase.</div>`;
  const tag = (v, cote) => v ? `<span class="tag-cmp ${cote}">${pastille(v.id)}${esc(v.etiquette)}${st(v) ? ` · ${st(v).med} fps` : ''}</span>` : '';
  const etiquetees = V.flatMap(v => (v.passages || []).flatMap(p => [
    p.captureImmobile && { src: p.captureImmobile, l: `${v.id}${p.n} · immobile` }, p.captureMarche && { src: p.captureMarche, l: `${v.id}${p.n} · en marchant` }]).filter(Boolean));
  return ctrl + `<div class="comparateur${c.reel ? ' reel' : ''}" style="--pos:${c.pos}%">
      <div class="cmp-vue"><div class="cmp-interieur">
        ${ia ? `<img class="cmp-a" src="${url(ia)}" alt="" draggable="false">` : '<div class="cmp-vide">Pas de capture</div>'}
        <div class="cmp-b">${ib ? `<img src="${url(ib)}" alt="" draggable="false">` : '<div class="cmp-vide">Pas de capture</div>'}</div>
        <div class="cmp-poignee"><span></span></div>
      </div></div>
      ${tag(va, 'gauche')}${tag(vb, 'droite')}
    </div>
    <p class="aide">Fais glisser pour comparer. Même sauvegarde et même vue pour toutes les variantes ; les passants et la lumière peuvent bouger un peu d'un essai à l'autre.</p>
    ${etiquetees.length ? `<div class="vignettes">${etiquetees.map(e =>
      `<button data-a="voirCapture" data-src="${esc(e.src)}" data-k="vc-${esc(e.src)}" title="${esc(e.l)}"><img src="${url(e.src)}" alt="${esc(e.l)}" loading="lazy"><span>${esc(e.l)}</span></button>`).join('')}</div>
      <p class="aide">Captures étiquetées (ce qui est testé et les fps en haut à gauche), prêtes à partager.</p>` : ''}`;
}

function tableauCharge(t) {
  const V = (t.variantes || []).filter(v => v.immobile || v.marche);
  if (!V.length) return '';
  const ph = S.tst.cmp.comp === 'marche' ? 'marche' : 'immobile';
  const s = v => v[ph] || {};
  const lignes = [
    ['Carte graphique', null],
    ['Charge (médiane)', v => s(v).gpuMed != null ? `${s(v).gpuMed} %` : null],
    ['Mémoire vidéo (max)', v => s(v).vramMax != null ? `${go(s(v).vramMax)} Go` : null],
    ['Puissance (médiane)', v => s(v).wattsMed != null ? `${nf0.format(s(v).wattsMed)} W` : null],
    ['Température (max)', v => s(v).tempMax != null ? `${s(v).tempMax} °C` : null],
    ['Fréquence (médiane)', v => s(v).mhzMed != null ? `${nf0.format(s(v).mhzMed)} MHz` : null],
    ['Processeur', null],
    ['Charge totale (médiane)', v => s(v).cpuMed ? `${nf0.format(s(v).cpuMed)} %` : null],
    ['Part du jeu (médiane)', v => s(v).cpuJeuMed ? `${nf0.format(s(v).cpuJeuMed)} %` : null],
    ['Cœur le plus chargé (moyenne)', v => s(v).cpuMax1 ? `${nf0.format(s(v).cpuMax1)} %` : null],
    ['Mémoire vive', null],
    ['Utilisée par le PC (max)', v => s(v).ramMax ? `${go(s(v).ramMax)} Go` : null],
    ['Utilisée par le jeu (max)', v => s(v).ramJeuMax ? `${go(s(v).ramJeuMax)} Go` : null],
  ];
  // Un groupe sans aucune valeur mesurée n'est pas affiché.
  let corps = '', groupe = null, rangs = '';
  const fermer = () => { if (groupe && rangs) corps += `<tr class="groupe"><td colspan="${V.length + 1}">${groupe}</td></tr>` + rangs; rangs = ''; };
  for (const [nom, f] of lignes) {
    if (!f) { fermer(); groupe = nom; continue; }
    if (V.some(v => f(v) != null)) rangs += `<tr><td class="secondaire">${nom}</td>${V.map(v => `<td class="n">${f(v) ?? '—'}</td>`).join('')}</tr>`;
  }
  fermer();
  return `<table class="resultats charge"><thead><tr><th></th>${V.map(v => `<th class="n">${pastille(v.id)}</th>`).join('')}</tr></thead><tbody>${corps}</tbody></table>`;
}

function coeurs(t) {
  const ph = S.tst.cmp.comp === 'marche' ? 'marche' : 'immobile';
  const V = (t.variantes || []).filter(v => v[ph]?.coeurs?.length);
  if (!V.length) return '';
  const types = t.typesCoeurs;
  const n = V[0][ph].coeurs.length;
  const etiq = i => types ? `${types[i]}` : '';
  return `<div class="coeurs">
    <div class="titre-champ">Charge de chaque cœur logique (moyenne)${types ? ' · P = cœur performance, E = cœur économe' : ''}</div>
    ${V.map(v => `<div class="rangee-coeurs">${pastille(v.id)}<div class="barres">${v[ph].coeurs.map((x, i) =>
      `<span class="barre" title="Cœur ${i}${types ? ` (${types[i]})` : ''} : ${Math.round(x)} %"><span style="height:${Math.max(2, x)}%;background:${couleur(indexVariante(v.id))}"></span></span>`).join('')}</div></div>`).join('')}
    <div class="rangee-coeurs"><span class="lettre vide-lettre"></span><div class="barres etiquettes">${Array.from({ length: n }, (_, i) => `<span>${etiq(i)}</span>`).join('')}</div></div>
  </div>`;
}

function reglagesTestes(V) {
  const avec = V.filter(v => (v.reglages || []).length);
  if (!avec.length) return '';
  return `<div class="titre-section">Réglages de chaque variante</div>
    ${avec.map(v => `<div class="reglages-variante"><div class="titre-champ">${pastille(v.id)}${esc(v.etiquette)}</div>
      <div class="diff">${v.reglages.map(ligneDiff).join('')}</div></div>`).join('')}
    <p class="aide">Par rapport aux réglages copiés avec la sauvegarde.</p>`;
}

/* ===================== actions ===================== */
Object.assign(ACTIONS, {
  nouveauTest: () => { S.tst.vue = 'nouveau'; rendre(true); essayer(chargerTests); },
  testsListe: () => { S.tst.vue = 'liste'; S.tst.res = null; rendre(true); essayer(chargerTests); },
  voirTest: el => essayer(() => ouvrirResultat(el.dataset.id)),
  typeTest: el => {
    const f = S.tst.f;
    f.type = el.dataset.t;
    if (f.type === 'configs' && !f.presets.length) {
      const r = runnerOpt(f.runner);
      f.presets = ['', ...(r?.presets || []).filter(p => p.type === 'config').slice(0, 1).map(p => p.id)];
    }
    rendre();
  },
  cocherRunner: el => {
    const l = S.tst.f.runners, id = el.dataset.id;
    S.tst.f.runners = l.includes(id) ? l.filter(x => x !== id) : [...l, id];
    rendre();
  },
  cocherPreset: el => {
    const l = S.tst.f.presets, id = el.dataset.id;
    S.tst.f.presets = l.includes(id) ? l.filter(x => x !== id) : [...l, id];
    rendre();
  },
  listeDepart: el => {
    const d = departsPrets();
    if (!d) return;
    const items = [{ l: 'La plus récente (comme avant)', id: '', coche: !S.tst.f.depart }];
    if (d.emplacements.length) {
      items.push({ sep: true }, { titre: 'Emplacements du jeu' });
      d.emplacements.forEach(e => items.push({ l: e.titre, sous: `${e.conteneur} · ${dateDepart(e.enregistreLe)}`, id: e.id, coche: S.tst.f.depart === e.id }));
    }
    if (d.gardees.length) {
      items.push({ sep: true }, { titre: 'Gardées pour les bancs' });
      d.gardees.forEach(g => items.push({ l: g.nom, sous: dateDepart(g.date), id: g.id, coche: S.tst.f.depart === g.id }));
    }
    ouvrirMenu(el, items, it => { S.tst.f.depart = it.id; rendre(); });
  },
  garderDepart: async () => {
    const x = departChoisi();
    if (!x || x.nom) return;
    const r = await dialogue({
      titre: 'Garder pour les bancs',
      texte: 'Une copie de cet emplacement est rangée à part : tu pourras partir de la même sauvegarde pour tous les bancs futurs, même si tu continues à jouer.',
      html: `<div class="formulaire"><label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${esc(x.titre)}"></label></div>`,
      boutons: [{ l: 'Annuler' }, { l: 'Garder', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      const res = await rpc('tests.garder', { runner: sourceDepart(), depart: x.id, nom: (r.champs?.nom || '').trim() || x.titre });
      S.tst.departs = null;
      S.tst.f.depart = res.id;
      await chargerDeparts();
      toast('Sauvegarde gardée pour les bancs.', 'ok');
    });
  },
  oublierDepart: async () => {
    const x = departChoisi();
    if (!x || !x.nom) return;
    const r = await dialogue({
      titre: 'Retirer cette sauvegarde ?',
      texte: `« ${x.nom} » ne sera plus proposée pour les bancs. Tes vraies sauvegardes ne changent pas.`,
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Retirer', cls: 'danger', v: 'ok' }],
    });
    if (!r) return;
    essayer(async () => {
      await rpc('tests.oublierDepart', { depart: x.id });
      S.tst.f.depart = '';
      S.tst.departs = null;
      await chargerDeparts();
    });
  },
  listeSauvegarde: el => ouvrirMenu(el, S.tst.options.runners.map(r => ({ l: nomRunnerOpt(r), id: r.id, coche: r.id === S.tst.f.sauvegarde, desactive: !r.testable, sous: r.testable ? '' : (r.raison || 'moteur introuvable') })),
    it => { S.tst.f.sauvegarde = it.id; S.tst.f.depart = ''; rendre(); }),
  listeRunnerTest: el => ouvrirMenu(el, S.tst.options.runners.map(r => ({ l: nomRunnerOpt(r), id: r.id, coche: r.id === S.tst.f.runner, desactive: !r.testable, sous: r.testable ? '' : (r.raison || 'moteur introuvable') })),
    it => {
      const f = S.tst.f;
      if (f.runner !== it.id) { f.runner = it.id; f.presets = ['']; f.reglage = null; f.a = f.b = null; }
      rendre();
    }),
  listeReglageTest: el => {
    let section = null;
    const items = [];
    for (const r of S.tst.regs || []) {
      const s = r.essentiel ? 'ess:' + r.section : r.section;
      if (s !== section) { if (items.length) items.push({ sep: true }); section = s; }
      items.push({ l: r.nom, sous: r.section, k: r.k, coche: r.k === S.tst.f.reglage });
    }
    ouvrirMenu(el, items, it => {
      const f = S.tst.f;
      f.reglage = it.k;
      const reg = S.tst.regs.find(x => x.k === it.k);
      f.a = reg.valeur && reg.options.some(o => o.v === reg.valeur) ? reg.valeur : reg.options[0].v;
      f.b = reg.options.find(o => o.v !== f.a)?.v ?? null;
      rendre();
    });
  },
  listeValeur: el => {
    const reg = (S.tst.regs || []).find(x => x.k === S.tst.f.reglage);
    if (!reg) return;
    const q = el.dataset.quoi;
    ouvrirMenu(el, reg.options.map(o => ({ l: o.l, v: o.v, coche: S.tst.f[q] === o.v })), it => { S.tst.f[q] = it.v; rendre(); });
  },
  passagesTest: el => { S.tst.f.passages = +el.dataset.n; rendre(); },
  lancerTest: async () => {
    const f = S.tst.f;
    const { v, raison } = variantesFormulaire();
    if (raison) return toast(raison, 'err');
    const min = Math.round(v.length * f.passages * (S.tst.options.secondesParEssai || 200) / 60);
    const r = await dialogue({
      titre: 'Lancer le test ?',
      texte: `Environ ${min} min. Le jeu va s'ouvrir et se fermer ${plur(v.length * f.passages, 'fois', 'fois')} tout seul. Ne touche ni au clavier ni à la souris pendant ce temps : le test envoie lui-même les touches au jeu.`,
      boutons: [{ l: 'Annuler' }, { l: 'Lancer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!r) return;
    essayer(async () => {
      const plan = { type: f.type, passages: f.passages, sauvegarde: f.type === 'runners' ? f.sauvegarde : f.runner, depart: f.depart || '', variantes: v };
      const res = await rpc('tests.lancer', { plan });
      S.tst.banc = { enCours: true, id: res.id, texte: 'Préparation' };
      S.tst.vue = 'liste';
      await chargerTests();
    });
  },
  annulerTest: async () => {
    const r = await dialogue({
      titre: 'Annuler le test ?', texte: 'Le jeu se ferme. Les essais déjà finis restent dans les résultats.',
      boutons: [{ l: 'Continuer le test', defaut: true }, { l: 'Annuler le test', cls: 'danger', v: 'ok' }],
    });
    if (r) essayer(() => rpc('tests.annuler'));
  },
  testAuto: async () => {
    const r = ra();
    const o = S.tst.options || await rpc('tests.options');
    const profils = (o.runners.find(x => x.id === r?.id)?.presets || []).filter(p => p.type === 'profil');
    if (!r || !profils.length) return toast('Pas de profils prêts pour ce runner.', 'err');
    const min = Math.round(profils.length * (o.secondesParEssai || 200) / 60);
    const d = await dialogue({
      titre: 'Trouver les meilleurs réglages ?',
      texte: `Le launcher essaie les profils ${profils.map(p => p.nom).join(', ')} avec ${nomRunner(r)}, depuis une copie de ta sauvegarde (environ ${min} min), puis applique le plus beau qui tient 30 fps. Tes réglages actuels restent dans l'historique. Ne touche pas au PC pendant le test.`,
      boutons: [{ l: 'Plus tard' }, { l: 'Lancer', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (!d) return;
    await essayer(async () => {
      const res = await rpc('tests.lancer', { plan: { type: 'auto' }, runner: r.id });
      S.tst.banc = { enCours: true, id: res.id, texte: 'Préparation' };
      if (S.onglet !== 'tests') allerA('tests'); else await chargerTests();
    });
  },
  phaseTest: el => { S.tst.cmp[el.dataset.cle === 'comp' ? 'comp' : 'phase'] = el.dataset.p; rendre(); },
  listeCmp: el => {
    const q = el.dataset.quoi;
    ouvrirMenu(el, (S.tst.res?.variantes || []).map(v => ({ l: `${v.id} · ${v.etiquette}`, id: v.id, coche: S.tst.cmp[q] === v.id })), it => { S.tst.cmp[q] = it.id; rendre(); });
  },
  tailleReelle: () => { S.tst.cmp.reel = !S.tst.cmp.reel; rendre(); },
  voirCapture: el => {
    const t = S.tst.res;
    fermerCouche();
    const c = $('#couche');
    c.innerHTML = `<div class="voile visionneuse" data-reel="0"><img src="${MEDIA}/tests/${esc(t.id)}/${esc(el.dataset.src)}" alt=""><p class="aide">Clic : taille réelle · Échap : fermer</p></div>`;
    const v = c.firstElementChild;
    v.addEventListener('click', () => { v.dataset.reel = v.dataset.reel === '1' ? '0' : '1'; });
  },
  copierRecap: el => essayer(async () => {
    const complet = el.dataset.quel === 'complet';
    await rpc('tests.copierRecap', { id: S.tst.res.id, quel: complet ? 'complet' : 'court' });
    toast(complet ? 'Récap complet copié : colle-le dans Discord ou Reddit.' : 'Image récap copiée : colle-la dans Discord ou Reddit.', 'ok');
  }),
  supprimerTest: async () => {
    const t = S.tst.res;
    const r = await dialogue({
      titre: `Supprimer « ${t.nom} » ?`, texte: 'Le dossier du test part dans la corbeille du launcher : rien n\'est effacé pour de bon.',
      boutons: [{ l: 'Annuler', defaut: true }, { l: 'Supprimer', cls: 'danger', v: 'ok' }],
    });
    if (!r) return;
    essayer(async () => { S.tst.liste = await rpc('tests.supprimer', { id: t.id }); S.tst.vue = 'liste'; S.tst.res = null; rendre(true); });
  },
});

/* Curseur du comparateur : glisser n'importe où (mode ajusté) ou la poignée (taille réelle). */
document.addEventListener('pointerdown', e => {
  const cmp = e.target.closest('.comparateur');
  if (!cmp || e.button !== 0) return;
  const reel = cmp.classList.contains('reel');
  if (reel && !e.target.closest('.cmp-poignee')) return;
  const zone = $('.cmp-interieur', cmp);
  if (!zone) return;
  e.preventDefault();
  const poser = ev => {
    const r = zone.getBoundingClientRect();
    const pos = Math.min(100, Math.max(0, (ev.clientX - r.left) / r.width * 100));
    S.tst.cmp.pos = Math.round(pos * 10) / 10;
    cmp.style.setProperty('--pos', `${S.tst.cmp.pos}%`);
  };
  poser(e);
  const bouger = ev => poser(ev);
  const fin = () => { removeEventListener('pointermove', bouger); removeEventListener('pointerup', fin); };
  addEventListener('pointermove', bouger);
  addEventListener('pointerup', fin);
});

/* Survol de la courbe : viseur + bulle avec la valeur de chaque variante. */
document.addEventListener('pointermove', e => {
  const gr = e.target.closest && e.target.closest('.graphe');
  if (!gr) return;
  const svg = $('svg', gr), bulle = $('.bulle', gr), viseur = $('.viseur', gr);
  const r = svg.getBoundingClientRect();
  const L = +gr.dataset.l, g = +gr.dataset.g, d = +gr.dataset.d, n = +gr.dataset.n, nImm = +gr.dataset.imm;
  const xv = (e.clientX - r.left) / r.width * L;
  if (xv < g - 4 || xv > L - d + 4) { bulle.style.display = 'none'; viseur.style.display = 'none'; return; }
  const i = Math.round((xv - g) / (L - g - d) * (n - 1));
  const series = JSON.parse(gr.dataset.series);
  const xi = g + i / Math.max(1, n - 1) * (L - g - d);
  viseur.setAttribute('x1', xi); viseur.setAttribute('x2', xi); viseur.style.display = '';
  const phase = i < nImm ? `Immobile · ${i + 1} s` : `En marchant · ${i - nImm + 1} s`;
  bulle.innerHTML = `<div class="bulle-titre">${phase}</div>${series.map(s => {
    const val = s.v[i];
    return `<div><span class="lettre" style="--c:${s.c}">${esc(s.id)}</span><span class="num">${val == null ? '—' : nf0.format(val) + ' fps'}</span></div>`;
  }).join('')}`;
  bulle.style.display = '';
  const px = xi / L * r.width;
  bulle.style.left = `${Math.min(r.width - 150, Math.max(0, px + 12))}px`;
});
document.addEventListener('pointerout', e => {
  const gr = e.target.closest && e.target.closest('.graphe');
  if (!gr || (e.relatedTarget && gr.contains(e.relatedTarget))) return;
  $('.bulle', gr).style.display = 'none';
  $('.viseur', gr).style.display = 'none';
});

/* ===================== événements du programme ===================== */
sur('banc', d => {
  const avant = S.tst.banc;
  S.tst.banc = d && d.enCours ? d : null;
  if (S.onglet === 'tests' && S.tst.vue === 'liste' && avant && S.tst.banc) {
    const b = $('#bloc-banc');
    if (b) { b.innerHTML = blocBanc(); return; }
  }
  if (!S.tst.banc && avant) {
    toast('Test terminé : résultats dans l\'onglet Tests.', 'ok');
    essayer(chargerTests);
    essayer(rechargerInit);
  }
  if (S.onglet === 'tests' || S.onglet === 'accueil') rendre();
});
sur('test', t => {
  if (S.tst.res && S.tst.res.id === t.id) { S.tst.res = t; if (S.onglet === 'tests' && S.tst.vue === 'resultat') rendre(); }
});
