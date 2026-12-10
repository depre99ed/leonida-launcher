'use strict';
/* Installation : runners depuis un lien ou un fichier, dossier du jeu, mises à jour,
   écran de bienvenue d'un nouveau joueur. Chargé après app.js. */

const taille = o => o == null ? '' : o >= 1073741824 ? `${nf1.format(o / 1073741824)} Go` : `${nf0.format(o / 1048576)} Mo`;
S.ins = null;   // installation en cours : { etape, texte, lu, total }

/* ===================== installation d'un runner ===================== */
function fenetreProgres() {
  const i = S.ins;
  if (!i) return;
  const c = $('#couche');
  let d = $('.dialogue.progres', c);
  if (!d) {
    fermerCouche();
    c.innerHTML = `<div class="voile"><div class="dialogue progres" role="dialog" aria-modal="true" aria-label="Installation">
      <h2>Installation</h2><p class="etape-ins"></p>
      <div class="progression"><div class="piste"><div class="rempli" style="width:0%"></div></div></div>
      <p class="chiffres-ins aide num"></p>
      <div class="boutons"><button class="btn discret" data-ins="annuler">Annuler</button></div></div></div>`;
    d = $('.dialogue.progres', c);
    $('[data-ins="annuler"]', d).addEventListener('click', () => rpc('runners.annulerInstallation').catch(() => { }));
  }
  $('.etape-ins', d).textContent = i.texte || '…';
  const pct = i.total ? Math.min(100, i.lu / i.total * 100) : (i.etape === 'telechargement' ? 5 : 100);
  $('.rempli', d).style.width = `${pct.toFixed(1)}%`;
  $('.rempli', d).classList.toggle('indetermine', !i.total && i.etape !== 'telechargement');
  $('.chiffres-ins', d).textContent = i.etape === 'telechargement' && i.lu ? `${taille(i.lu)}${i.total ? ` sur ${taille(i.total)}` : ''}` : '';
}

sur('installation', d => {
  if (S.maj && S.maj.phase === 'cours') { majProgres(d); return; }   // mise à jour groupée : sa propre fenêtre
  S.ins = d && d.enCours ? d : null;
  if (S.ins) fenetreProgres();
  else if ($('#couche .dialogue.progres')) fermerCouche();
});

// Formulaire commun : nom, fichier (si plusieurs), sauvegardes copiées, runner utilisé ensuite.
async function formulaireInstallation({ fichiers, nom, source }) {
  const autres = (S.init?.runners || []).filter(r => r.testable);
  const actif = ra();
  const resumePC = typeof resumePCFormulaire === 'function' ? await resumePCFormulaire() : '';
  const liste = fichiers && fichiers.length > 1
    ? `<div class="formulaire-ligne"><span class="libelle">Fichier</span><div class="radios">${fichiers.map((f, i) =>
        `<label class="radio"><input type="radio" name="fichier" value="${i}" ${i === 0 ? 'checked' : ''}><span>${esc(f.nom)}${f.taille ? ` <span class="sous">· ${taille(f.taille)}</span>` : ''}${i === 0 ? ' <span class="sous">· conseillé pour ce PC</span>' : ''}</span></label>`).join('')}</div></div>`
    : fichiers && fichiers.length === 1 ? `<label>Fichier<span class="lecture">${esc(fichiers[0].nom)}${fichiers[0].taille ? ` · ${taille(fichiers[0].taille)}` : ''}</span></label>` : '';
  const r = await dialogue({
    titre: 'Installer ce runner', large: true, texte: source,
    html: `<div class="formulaire">
      ${resumePC}
      ${liste}
      <label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${esc(nom)}"></label>
      ${autres.length && actif ? `<label class="case-a-cocher"><input type="checkbox" name="copier" checked><span>Copier mes sauvegardes et réglages de ${esc(nomRunner(actif))}<span class="sous"> · une vraie copie : l'original n'est pas touché</span></span></label>` : ''}
      <label class="case-a-cocher"><input type="checkbox" name="utiliser" checked><span>Utiliser ce runner pour jouer</span></label>
    </div>`,
    boutons: [{ l: 'Annuler' }, { l: 'Installer', cls: 'principal', v: 'ok', defaut: true }],
  });
  if (!r) return null;
  return {
    fichier: fichiers ? fichiers[+(r.champs.fichier || 0)] : null,
    nom: (r.champs.nom || '').trim() || nom,
    copierDe: r.champs.copier && actif ? actif.id : null,
    utiliser: !!r.champs.utiliser,
  };
}

async function installer(params) {
  S.ins = { etape: 'telechargement', texte: 'Préparation' };
  fenetreProgres();
  try {
    const res = await rpc('runners.installer', params);
    S.ins = null;
    fermerCouche();
    S.init = res.init;
    oublierCaches();
    rendre();
    toast(`« ${params.nom} » installé. ${res.texte || ''}`, 'ok');
    return res;
  } catch (e) {
    S.ins = null;
    fermerCouche();
    if (!/annul/i.test(e.message)) toast(e.message, 'err');
    return null;
  }
}

async function ajouterDepuisLien(lienParDefaut = '') {
  const r = await dialogue({
    titre: 'Ajouter un runner depuis un lien',
    texte: 'Un lien GitHub (dépôt ou version), un partage GoFile ou un lien direct vers un .zip, .7z ou .exe.',
    html: `<div class="formulaire"><label>Lien<input class="champ" name="lien" type="text" spellcheck="false" placeholder="https://github.com/… ou https://gofile.io/d/…" value="${esc(lienParDefaut)}"></label></div>`,
    boutons: [{ l: 'Annuler' }, { l: 'Continuer', cls: 'principal', v: 'ok', defaut: true }],
  });
  if (!r) return;
  let fichiers;
  try {
    toast('Lecture du lien…');
    fichiers = await rpc('runners.resoudre', { lien: r.champs.lien });
  } catch (e) { toast(e.message, 'err'); return; }
  const f0 = fichiers[0];
  const nom = f0.depot ? f0.depot.split('/')[1].replace(/[-_]/g, ' ') : f0.nom.replace(/\.(zip|7z|rar|exe)$/i, '');
  const source = f0.depot ? `Dépôt GitHub ${f0.depot}, version ${f0.version}. Les mises à jour seront proposées en un clic.`
    : f0.type === 'gofile' ? 'Partage GoFile.' : 'Lien direct.';
  const choix = await formulaireInstallation({ fichiers: fichiers.map(f => ({ ...f, nom: f.nom, taille: f.taille })), nom, source: `${source} N'installe que des runners de sources que tu connais.` });
  if (!choix) return;
  await installer({ fichier: choix.fichier, nom: choix.nom, copierDe: choix.copierDe, utiliser: choix.utiliser });
}

async function ajouterDepuisFichier() {
  let d;
  try { d = await rpc('runners.choisirFichier'); } catch (e) { toast(e.message, 'err'); return; }
  if (!d) return;
  if (d.programme) return ajouterProgramme(d.programme);
  const choix = await formulaireInstallation({ nom: d.nom, source: 'L\'archive est décompressée dans le dossier « installations » du launcher.' });
  if (!choix) return;
  await installer({ chemin: d.archive, nom: choix.nom, copierDe: choix.copierDe, utiliser: choix.utiliser });
}

// Un programme déjà installé (ex. Causeway) : reconnu sur place, rien n'est copié.
async function ajouterProgramme(d) {
  const r = await dialogue({
    titre: 'Ajouter un runner', texte: d.typeTexte, large: true,
    html: `<div class="formulaire">
      <label>Programme<span class="lecture">${esc(d.exe)}</span></label>
      <label>Nom<input class="champ" name="nom" type="text" spellcheck="false" value="${esc(d.nom || '')}"></label>
      ${d.larp ? `<label>Version<span class="lecture">${esc(d.version || 'lue dans BUILD.txt')}</span></label>`
        : `<label>Version<input class="champ" name="version" type="text" spellcheck="false" value="${esc(d.version || '')}"></label>
           <label>Arguments<input class="champ" name="arguments" type="text" spellcheck="false" value="${esc(d.arguments || '')}"></label>`}
    </div>`,
    boutons: [{ l: 'Annuler' }, { l: 'Ajouter', cls: 'principal', v: 'ok', defaut: true }],
  });
  if (!r) return;
  essayer(async () => {
    S.init = await rpc('runners.ajouter', { proposition: d.proposition, ...r.champs });
    toast(`Runner « ${r.champs.nom.trim()} » ajouté.`, 'ok');
    rendre();
  });
}

/* ===================== dossier du jeu ===================== */
async function chercherJeu() {
  toast('Recherche du jeu sur tes disques…');
  let l;
  try { l = await rpc('jeu.chercher'); } catch (e) { toast(e.message, 'err'); return; }
  if (!l.length) { toast('Jeu introuvable. Choisis son dossier à la main.', 'err'); return; }
  if (l.length === 1) return choisirJeu(l[0]);
  const ancre = $('[data-a="chercherJeu"]') || $('#vue');
  ouvrirMenu(ancre, l.map(d => ({ l: d, d, coche: d === S.init?.dossierJeu })), it => choisirJeu(it.d));
}
async function choisirJeu(d) {
  await essayer(async () => {
    S.init = await rpc('jeu.choisir', { dossier: d });
    toast('Dossier du jeu enregistré.', 'ok');
    rendre();
  });
}

function blocJeu() {
  const d = S.init?.dossierJeu;
  return `<div class="bloc-jeu">
    <div class="titre-section">Jeu</div>
    <div class="ligne-jeu">
      <div style="min-width:0"><div class="nom-runner" style="font-size:14px">${d ? 'Dossier du jeu' : '<span class="point err"></span> Jeu introuvable'}</div>
        <div class="chemin">${esc(d || `Le dossier qui contient game_scarlett_master.exe (les fichiers du jeu ne sont pas fournis).`)}</div></div>
      <div class="boutons"><button class="btn discret petit" data-a="chercherJeu" data-k="cj">Rechercher</button>
        <button class="btn second petit" data-a="parcourirJeu" data-k="pj">Choisir le dossier…</button></div>
    </div>${typeof detailFichiersJeu === 'function' ? detailFichiersJeu() : ''}</div>`;
}

function bandeauMajLauncher() {
  const m = S.init?.majLauncher;
  if (!m) return '';
  return `<div class="bandeau maj-launcher"><span class="point attente"></span><span>${esc(S.init.marque)} ${esc(m.version)} est disponible.</span>
    <button class="btn second petit" data-a="majLauncher" data-k="ml">Mettre à jour et redémarrer</button></div>`;
}

/* ===================== bienvenue (premier lancement) ===================== */
/* Guide en quatre écrans, un à la fois : trouver le jeu, reprendre les sauvegardes, installer le runner, régler pour ce PC.
   Chaque écran : un titre, une phrase, au besoin un détail, UN bouton principal ; « Retour » revient d'un écran.
   S.guide.sauv : étape « sauvegardes » { etat, a, coches, nb } · S.guide.vue : écran choisi avec Continuer / Retour
   (sinon celui que l'état du launcher désigne) · S.guide.dernier : écran déjà dessiné (seul un vrai changement s'anime). */
S.guide = { sauv: null, vue: null, dernier: null };
const NB_ETAPES_GUIDE = 4;

// Cherche (lecture seule) les sauvegardes des autres runners dès que le jeu est trouvé.
async function lancerRechercheGuide() {
  if (S.guide.sauv) return;
  S.guide.sauv = { etat: 'recherche' };
  try {
    const a = await rpc('sauvegardes.guide');
    S.guide.sauv = a.elements.length ? { etat: 'liste', a, coches: new Set(a.elements.filter(x => x.coche).map(x => x.id)) } : { etat: 'rien' };
  } catch (e) { S.guide.sauv = { etat: 'erreur', erreur: e.message }; }
  if (besoinBienvenue()) rendre();
}

document.addEventListener('change', e => {
  const el = e.target;
  const g = S.guide.sauv;
  if (!el.dataset || !el.dataset.gimp || !g || !g.coches) return;
  if (el.checked) g.coches.add(el.dataset.gimp); else g.coches.delete(el.dataset.gimp);
  rendre();
});

function besoinBienvenue() {
  const i = S.init;
  return i && (!i.accueilli || !i.runners.length || !i.dossierJeu) && !S.jeu.enCours && !S.tst.banc;
}

// Écran que désigne l'état : jeu à trouver, puis sauvegardes à traiter, puis runner. Jamais plus loin que le runner :
// la suite (réglages) s'ouvre avec « Continuer », pour que chaque résultat soit vu.
function etapeAutoGuide(i, g) {
  if (!i.dossierJeu) return 1;
  const resolue = i.sauvegardesProposees || (g && (g.etat === 'rien' || g.etat === 'passe'));
  return resolue ? 3 : 2;
}

const bGuide = (cls, action, k, html, off = false) =>
  `<button class="btn ${cls}" data-a="${action}" data-k="${k}"${cls === 'principal' ? ' data-defaut="1"' : ''}${off ? ' disabled' : ''}>${html}</button>`;
const statutGuide = (html, attente = false) => `<div class="guide-statut">${attente ? '<span class="point attente"></span>' : ic('coche', 16)}${html}</div>`;

// Chaque écran rend { titre, texte, corps, principal, second } (HTML) ; « Continuer » est ajouté par le dessin.
function ecranJeu(c) {
  const suite = bGuide('principal', 'guideSuivant', 'g-suite', 'Continuer');
  if (!c.jeu) return {
    titre: 'Trouve le jeu',
    texte: 'Le launcher cherche sur tes disques le dossier qui contient game_scarlett_master.exe. Les fichiers du jeu ne sont pas fournis.',
    corps: '',
    principal: bGuide('principal', 'chercherJeu', 'g-cj', 'Rechercher le jeu'),
    second: bGuide('discret', 'parcourirJeu', 'g-pj', 'Choisir le dossier…'),
  };
  return {
    titre: 'Trouve le jeu', texte: '',
    corps: statutGuide(`<span class="chemin-guide">${esc(c.jeu)}</span>`) + (typeof detailFichiersJeu === 'function' ? detailFichiersJeu() : ''),
    principal: suite,
    second: bGuide('discret', 'chercherJeu', 'g-cj', 'Chercher ailleurs') + bGuide('discret', 'parcourirJeu', 'g-pj', 'Choisir le dossier…'),
  };
}

function ecranSauvegardes(c) {
  const g = S.guide.sauv, i = S.init;
  const R = (texte, corps, principal, second = '') => ({ titre: 'Reprends tes sauvegardes', texte, corps, principal, second });
  const suite = bGuide('principal', 'guideSuivant', 'g-suite', 'Continuer');
  if (!g && i.sauvegardesProposees) return R('Étape déjà traitée. Tu peux importer d\'autres sauvegardes depuis l\'onglet Sauvegardes.', '', suite);
  if (!g || g.etat === 'recherche')
    return R('', statutGuide('<span>Recherche des sauvegardes de tes autres runners…</span>', true), bGuide('principal', 'guideSuivant', 'g-suite', 'Continuer', true), bGuide('discret', 'guidePasser', 'g-gp', 'Passer'));
  if (g.etat === 'rien') return R('Aucune sauvegarde d\'un autre runner trouvée sur ce PC : rien à reprendre.', '', suite);
  if (g.etat === 'erreur')
    return R('', `<div class="guide-erreur" role="alert"><strong>${esc(g.erreur || 'Erreur inconnue')}</strong><span>La recherche a échoué. Tu pourras importer tes sauvegardes plus tard, dans l'onglet Sauvegardes.</span></div>`,
      suite, bGuide('discret', 'guideReessayer', 'g-re', 'Réessayer'));
  if (g.etat === 'passe') return R('Passé. Tu pourras les importer plus tard depuis l\'onglet Sauvegardes.', '', suite);
  if (g.etat === 'fait')
    return R('', statutGuide(`<span>${g.differe ? 'Elles seront copiées dès que le runner sera installé.' : g.nb ? esc(plur(g.nb, 'sauvegarde importée', 'sauvegardes importées')) + '.' : g.nb === 0 ? 'Rien n\'a été importé.' : 'Import terminé.'}</span>`), suite);
  if (g.etat === 'import') return R('', statutGuide('<span>Import en cours…</span>', true), bGuide('principal', 'guideSuivant', 'g-suite', 'Continuer', true));
  // liste
  const a = g.a;
  const lignes = a.elements.map(x => `<label class="ligne-imp">
      <input type="checkbox" data-gimp="${esc(x.id)}" data-k="gimp-${esc(x.id)}" ${g.coches.has(x.id) ? 'checked' : ''}>
      <span class="txt"><span class="nom">${esc(x.titre)}</span>
        <span class="sous num">${esc(dateJeu(x.enregistreLe))} · ${esc(tailleSauv(x.taille))} · ${esc(x.sourceLibelle)}</span></span>
      <span class="etat-imp ${x.etat === 'nouveau' || x.etat === 'plusrecent' ? 'fort' : ''}">${esc(ETATS_IMPORT[x.etat] || x.etat)}</span>
    </label>`).join('');
  const n = g.coches.size;
  return R(`Le launcher a trouvé des sauvegardes d'autres runners sur ce PC. Rien n'est modifié dans leurs dossiers et rien n'est écrasé chez toi${a.sansCible ? ' : elles seront copiées dès que le runner sera installé' : ''}.`,
    `<div class="liste-imp">${lignes}</div>`,
    bGuide('principal', 'guideImporter', 'g-gi', n > 1 ? `Importer ${n} sauvegardes` : 'Importer', !n), bGuide('discret', 'guidePasser', 'g-gp', 'Passer'));
}

// Résultat de la vérification du PC : une ligne, le détail se déplie (déjà ouvert s'il y a un point à surveiller).
function resumePCGuide() {
  if (typeof declencherVerifPC !== 'function') return '';
  declencherVerifPC();
  const r = S.pcv.res;
  if (!r) return S.pcv.erreur ? '' : statutGuide('<span>Vérification de ton PC…</span>', true);
  const c = r.recommandation;
  return `<details class="guide-pc" ${r.global === 'ok' ? '' : 'open'}>
    <summary>${icVerdict(r.global, 18)}<strong>${esc(r.resume)}</strong><span class="plus">${ic('bas', 14)}</span></summary>
    <div class="verif-compact">${r.points.filter(aSurveiller).map(ligneVerif).join('')}
      ${c ? `<div class="verif-conseil"><div class="l"><b>Build du runner</b><span>${esc(c.texteBuild)}</span></div>
        ${c.texteProfil ? `<div class="l"><b>Profil de réglages</b><span>${esc(c.texteProfil)}</span></div>` : ''}</div>` : ''}
      <details class="verif-tout"><summary>Tout voir</summary><div class="verif-grille">${grilleVerif(r.points)}</div>${conseilVerif(c)}</details>
    </div></details>`;
}

function ecranRunner(c) {
  const R = c.runners, defaut = c.defaut;
  const titre = 'Installe le runner';
  if (R.length) {
    const r = ra() || R[0];
    return { titre, texte: '',
      corps: statutGuide(`<span>${esc(nomRunner(r))}${R.length > 1 ? ` et ${plur(R.length - 1, 'autre')}` : ''}</span>`),
      principal: bGuide('principal', 'guideSuivant', 'g-suite', 'Continuer'), second: '' };
  }
  const ok = !!c.jeu;
  return { titre,
    texte: !ok ? 'Le runner est le programme qui fait tourner le jeu sur PC. Trouve d\'abord le jeu.'
      : defaut ? `Le runner est le programme qui fait tourner le jeu sur PC. On te conseille ${esc(defaut.nom)}.` : 'Le runner est le programme qui fait tourner le jeu sur PC.',
    corps: ok ? resumePCGuide() : '',
    principal: defaut ? bGuide('principal', 'installerDefaut', 'g-id', `Installer ${esc(defaut.nom)}`, !ok) : bGuide('principal', 'ajouterRunner', 'g-ar', 'Ajouter un runner…', !ok),
    second: defaut ? bGuide('discret', 'ajouterRunner', 'g-ar', 'Un autre runner…', !ok) : '' };
}

function ecranReglages(c) {
  const pret = c.jeu && c.runners.length;
  return { titre: 'Règle pour ton PC',
    texte: 'Un test automatique d\'environ 10 min essaie plusieurs réglages sur ton PC et garde le plus beau qui tient 30 fps.',
    corps: '<p class="aide">Tu pourras le lancer plus tard, dans Réglages, onglet Presets.</p>',
    principal: bGuide('principal', 'guideReglages', 'g-ta', 'Trouver mes réglages', !pret),
    second: bGuide('discret', 'terminerBienvenue', 'g-fin', 'Plus tard, jouer', !pret) };
}

// Le guide : un écran à la fois, progression « Étape X sur N », retour possible.
function vueBienvenue() {
  const i = S.init;
  const jeu = i.dossierJeu;
  const runners = i.runners || [];
  const g = S.guide.sauv;
  if (jeu && !i.sauvegardesProposees && !g) setTimeout(lancerRechercheGuide, 0);
  const max = !jeu ? 1 : !runners.length ? 3 : NB_ETAPES_GUIDE;
  const n = Math.min(S.guide.vue ?? etapeAutoGuide(i, g), max);
  const c = { jeu, runners, defaut: i.runnerDefaut };
  const e = [ecranJeu, ecranSauvegardes, ecranRunner, ecranReglages][n - 1](c);
  const anime = S.guide.dernier !== n;
  S.guide.dernier = n;
  const segments = Array.from({ length: NB_ETAPES_GUIDE }, (_, k) => `<span class="${k < n ? 'fait' : ''}"></span>`).join('');
  return `<section class="accueil bienvenue">
    <div class="guide">
      <div class="guide-haut"><span class="guide-etape-n">Étape ${n} sur ${NB_ETAPES_GUIDE}</span>
        <span class="guide-liens">${n > 1 ? `<button class="lien" data-a="guideRetour" data-k="g-ret">${ic('retour', 12)}<span>Retour</span></button>` : ''}
          ${jeu && runners.length ? '<button class="lien" data-a="terminerBienvenue" data-k="g-passer">Passer le guide</button>' : ''}</span></div>
      <div class="guide-progres" role="progressbar" aria-valuemin="1" aria-valuemax="${NB_ETAPES_GUIDE}" aria-valuenow="${n}">${segments}</div>
      <div class="guide-contenu${anime ? ' entree-etape' : ''}">
        <h1>${esc(e.titre)}</h1>
        ${e.texte ? `<p class="guide-texte">${e.texte}</p>` : ''}
        ${e.corps ? `<div class="guide-corps">${e.corps}</div>` : ''}
        <div class="guide-pied">
          ${e.principal}${e.second}
        </div>
      </div>
    </div>
  </section>`;
}

// Change d'écran « à la main » : le focus clavier suit le nouveau bouton principal.
function guideAller(n) {
  S.guide.vue = Math.max(1, Math.min(NB_ETAPES_GUIDE, n));
  rendre();
  if (navClavierActive()) requestAnimationFrame(focusDefaut);
}

/* ===================== actions ===================== */
Object.assign(ACTIONS, {
  ajouterRunner: el => ouvrirMenu(el, [
    { l: 'Depuis un lien', sous: 'GitHub, GoFile, lien direct', q: 'lien' },
    { l: 'Depuis un fichier du PC', sous: '.zip, .7z, .rar ou programme', q: 'fichier' },
  ], it => it.q === 'lien' ? ajouterDepuisLien() : ajouterDepuisFichier()),
  installerDefaut: () => {
    const d = S.init.runnerDefaut;
    if (d) ajouterDepuisLien(`https://github.com/${d.depot}`);
  },
  chercherJeu: () => chercherJeu(),
  parcourirJeu: () => essayer(async () => {
    const i = await rpc('jeu.parcourir');
    if (i) { S.init = i; toast('Dossier du jeu enregistré.', 'ok'); rendre(); }
  }),
  terminerBienvenue: () => essayer(async () => { S.init = await rpc('accueil.terminer'); rendre(true); }),
  guideSuivant: () => guideAller((S.guide.dernier || 1) + 1),
  guideRetour: () => guideAller((S.guide.dernier || 2) - 1),
  guideReessayer: () => { S.guide.sauv = null; rendre(); },
  // Le test automatique remplace le guide à l'écran : le guide est considéré comme terminé une fois le test lancé.
  guideReglages: async () => {
    await ACTIONS.testAuto();
    if (S.tst.banc) await essayer(async () => { S.init = await rpc('accueil.terminer'); });
  },
  guideImporter: () => essayer(async () => {
    const g = S.guide.sauv;
    if (!g || !g.coches || !g.coches.size) return;
    const ids = [...g.coches];
    g.etat = 'import';
    rendre();
    try {
      if (g.a.sansCible) {
        const d = await rpc('sauvegardes.differer', { apercu: g.a.id, ids });
        Object.assign(g, { etat: 'fait', differe: !d.applique });
      } else {
        const res = await rpc('sauvegardes.importer', { runner: ra().id, apercu: g.a.id, ids, stockage: !!g.a.stockage });
        await rpc('sauvegardes.guideTermine', {});
        Object.assign(g, { etat: 'fait', nb: res.importees.length });
        if (res.echecs.length) toast(`${plur(res.echecs.length, 'sauvegarde n\'a pas pu être importée', 'sauvegardes n\'ont pas pu être importées')}.`, 'err');
      }
    } catch (e) { g.etat = 'liste'; toast(e.message, 'err'); }
    rendre();
  }),
  guidePasser: () => essayer(async () => {
    S.guide.sauv = { etat: 'passe' };
    await rpc('sauvegardes.guideTermine', { passer: '1' });
    rpc('sauvegardes.oublier').catch(() => { });
    rendre();
  }),
  majRunner: el => essayer(async () => {
    S.ins = { etape: 'recherche', texte: 'Recherche de la dernière version' };
    fenetreProgres();
    try {
      S.init = await rpc('runners.mettreAJour', { id: el.dataset.id });
      oublierCaches();
      toast('Runner mis à jour. Tes sauvegardes, ton cache et tes réglages sont gardés.', 'ok');
    } finally { S.ins = null; fermerCouche(); rendre(); }
  }),
  majLauncher: () => {
    proposerMajs(S.init?.majs || [], true);
  },
});

/* ===================== mises à jour automatiques (launcher et runners) ===================== */
S.majVues = new Set();      // mises à jour déjà proposées pendant cette session : « Plus tard » = on redemande au prochain lancement
S.majEnCours = false;

// Notes d'une release GitHub dans la langue de l'interface. Nos notes écrivent chaque ligne en français puis en anglais
// (séparées par « · » sur une même ligne, ou sur deux lignes qui se suivent) : on garde la langue demandée.
function notesPourLangue(corps, langue) {
  if (!corps) return [];
  const motsEn = /\b(the|and|with|to|new|fixed|fix|added|adds|for|of|now|is|are|you|your|when|can|setting|settings|default|model|again|by|in|on|from|only|will|it|panel)\b/gi;
  const motsFr = /\b(le|la|les|et|avec|pour|de|du|des|un|une|ajout|ajouté|ajoute|correction|corrigé|nouveau|nouvelle|dans|est|sont|ton|tes|quand|peut|réglage|réglages|par|en|sur|depuis|seulement|sera)\b|[àâçéèêëîïôûùü]/gi;
  const nettoyer = s => s.replace(/\[([^\]]+)\]\([^)]*\)/g, '$1').replace(/[*_`]+/g, '').replace(/\s+/g, ' ').trim();
  const sortie = [];
  for (let l of String(corps).replace(/\r/g, '').split('\n')) {
    l = l.trim();
    if (!l || /^#{1,6}\s/.test(l) || /^[-_*]{3,}$/.test(l)) continue;
    if (/^\*{0,2}\s*(installer|install)\b/i.test(l)) break;          // à partir des consignes d'installation, ce ne sont plus des nouveautés
    if (/sha-?256/i.test(l)) continue;
    l = nettoyer(l.replace(/^[-*•]\s+/, ''));
    if (!l || /^(nouveautés|what'?s new)\b/i.test(l)) continue;
    const parties = l.split(' · ');
    if (parties.length === 2) l = parties[langue === 'en' ? 1 : 0].trim();
    else {
      const en = (l.match(motsEn) || []).length, fr = (l.match(motsFr) || []).length;
      if (en !== fr && (en > fr) !== (langue === 'en')) continue;   // la ligne de l'autre langue
    }
    if (l && sortie[sortie.length - 1] !== l) sortie.push(l);
  }
  return sortie.slice(0, 14);
}

/* Fenêtre unique des mises à jour : ce qui est disponible (runners et launcher), puis tout s'installe en un geste,
   les runners d'abord, le launcher en dernier (il se relance). La logique C# (téléchargement, vérification, remplacement)
   est inchangée : runners.mettreAJour puis launcher.mettreAJour, appelés l'un après l'autre. */
S.maj = null;   // { phase: 'choix' | 'cours' | 'fini' | 'erreur', items: [...], ouvert: Set, courant, annule, redemarre }

const majGarde = items => {
  const l = [];
  if (items.some(it => it.m.type === 'runner')) l.push('Tes sauvegardes, ton cache de shaders et tes réglages sont gardés.');
  if (items.some(it => it.m.type === 'launcher')) l.push('Le launcher redémarre tout seul ; tes runners, tests et sauvegardes ne sont pas touchés.');
  return l.map(x => `<span>${esc(x)}</span> `).join('');   // une phrase par nœud : chacune se traduit seule
};
const majPhases = { recherche: 'Recherche de la dernière version', telechargement: 'Téléchargement', decompression: 'Décompression', remplacement: 'Installation' };

function majLigneChoix(it, i) {
  const m = it.m, ouvert = S.maj.ouvert.has(i);
  const visibles = ouvert ? it.notes : it.notes.slice(0, 3);
  const reste = it.notes.length - 3;
  return `<section class="maj-ligne">
    <div class="maj-ligne-tete">
      <div class="maj-qui"><span class="maj-type"><span class="point attente"></span>${m.type === 'launcher' ? 'Launcher' : 'Runner'}</span><strong>${esc(m.nom)}</strong></div>
      <div class="maj-versions num"><span>${esc(m.installee || '')} → <b>${esc(m.nouvelle)}</b></span>${m.taille ? `<span class="maj-taille">${esc(taille(m.taille))}</span>` : ''}</div>
    </div>
    ${visibles.length ? `<ul class="notes-maj">${visibles.map(n => `<li>${esc(n)}</li>`).join('')}</ul>` : '<p class="maj-vide">Pas de notes pour cette version.</p>'}
    ${reste > 0 ? `<button class="lien-notes" data-maj="notes" data-i="${i}">${ouvert ? 'Voir moins' : `Voir les ${reste} autres`}</button>` : ''}
  </section>`;
}

function majEtape(it, i) {
  const m = it.m;
  const puce = it.etat === 'fait' ? `<span class="maj-puce fait">${ic('coche', 14)}</span>`
    : `<span class="maj-puce ${it.etat}"><span class="point ${it.etat === 'erreur' ? 'err' : it.etat === 'encours' ? 'attente' : ''}"></span></span>`;
  let detail = '';
  if (it.etat === 'attente') detail = i > 0 && S.maj.items[i - 1].etat !== 'fait' && S.maj.phase === 'erreur' ? 'Pas encore commencé' : 'En attente';
  else if (it.etat === 'fait') detail = m.type === 'launcher' ? (it.texte || 'Prêt') : 'Installé';
  else if (it.etat === 'encours') detail = it.texte || majPhases[it.etape] || 'Préparation';
  else detail = 'Interrompu';
  const barre = it.etat === 'encours'
    ? `<div class="progression"><div class="piste"><div class="rempli${!it.total && it.etape !== 'telechargement' ? ' indetermine' : ''}" style="width:${majPourcent(it)}%"></div></div><div class="maj-chiffres aide num">${esc(majChiffres(it))}</div></div>` : '';
  return `<li class="maj-etape ${it.etat}" data-i="${i}">${puce}
    <div class="maj-corps"><div class="maj-nom"><strong>${esc(m.nom)}</strong><span class="num">${esc(m.nouvelle)}</span></div>
      <div class="maj-detail">${esc(detail)}</div>${barre}</div></li>`;
}
const majPourcent = it => it.total ? Math.min(100, it.lu / it.total * 100).toFixed(1) : (it.etape === 'telechargement' ? 4 : 100);
const majChiffres = it => it.etape === 'telechargement' && it.lu ? `${taille(it.lu)}${it.total ? ` sur ${taille(it.total)}` : ''}` : '';

function majAideErreur(msg) {
  if (/internet|réseau|network|connexion|timed? ?out|resolve|HttpRequest|SSL|TLS|socket|délai/i.test(msg)) return 'Vérifie ta connexion internet, puis réessaie.';
  if (/jeu tourne|Ferme le jeu|test automatique|déjà en cours/i.test(msg)) return 'Termine ce qui est en cours, puis réessaie.';
  return 'Rien n\'est cassé : si un échange de fichiers échoue, l\'ancienne version est remise. Tu peux réessayer, ou garder la version actuelle.';
}

function majContenu() {
  const M = S.maj, n = M.items.length;
  if (M.phase === 'choix') {
    return `<h2 id="maj-titre">${n > 1 ? 'Mises à jour disponibles' : 'Mise à jour disponible'}</h2>
      <p class="maj-intro">${n > 1 ? 'Tout s\'installe en une fois : les runners d\'abord, puis le launcher, qui redémarre.' : 'Voici ce qui change.'}</p>
      <div class="maj-liste">${M.items.map(majLigneChoix).join('')}</div>
      <p class="aide maj-garde">${majGarde(M.items)}</p>
      <div class="boutons"><button class="btn discret" data-maj="plus-tard">Plus tard</button>
        <button class="btn principal" data-maj="go" data-defaut="1">${n > 1 ? 'Tout mettre à jour' : 'Mettre à jour'}</button></div>`;
  }
  const err = M.items.find(x => x.etat === 'erreur');
  const titre = M.phase === 'fini' ? 'Tout est à jour' : M.phase === 'erreur' ? 'La mise à jour n\'a pas abouti' : M.redemarre ? 'Redémarrage du launcher' : 'Mise à jour en cours';
  const sous = M.phase === 'fini' ? (n > 1 ? `${n} éléments installés.` : '')
    : M.phase === 'erreur' ? ''
    : M.redemarre ? 'Le launcher se ferme et se rouvre dans un instant.'
    : `${n > 1 ? `Étape ${Math.min(M.courant + 1, n)} sur ${n} · ` : ''}Ne ferme pas le launcher.`;
  const peutAnnuler = M.phase === 'cours' && !M.redemarre && M.items[M.courant]?.m.type === 'runner' && M.items[M.courant].etape !== 'remplacement';
  return `<h2 id="maj-titre">${esc(titre)}</h2>${sous ? `<p class="maj-intro">${esc(sous)}</p>` : ''}
    <ol class="maj-etapes">${M.items.map(majEtape).join('')}</ol>
    ${err ? `<div class="maj-erreur" role="alert"><strong>${esc(err.erreur || 'Erreur inconnue')}</strong><span>${esc(majAideErreur(err.erreur || ''))}</span></div>` : ''}
    <div class="boutons">${M.phase === 'cours' ? (peutAnnuler ? '<button class="btn discret" data-maj="annuler">Annuler</button>' : '')
      : M.phase === 'erreur' ? `<button class="btn discret" data-maj="fermer">Fermer</button><button class="btn principal" data-maj="go" data-defaut="1">Réessayer</button>`
      : '<button class="btn principal" data-maj="fermer" data-defaut="1">Fermer</button>'}</div>`;
}

// Nouveau dessin complet (changement d'étape) ; les progressions du téléchargement se posent sur place (majProgresSurPlace).
function dessinerMaj() {
  const M = S.maj, dlg = $('#couche .dialogue.maj');
  if (!M || !dlg) return;
  const actif = document.activeElement && dlg.contains(document.activeElement) ? document.activeElement.dataset.maj : null;
  $('.maj-contenu', dlg).innerHTML = majContenu();
  M.signature = majSignature();
  const cible = (actif && $(`[data-maj="${actif}"]`, dlg)) || $('[data-defaut]', dlg);
  if (cible) cible.focus({ preventScroll: true });
}
const majSignature = () => S.maj.phase + '|' + S.maj.courant + '|' + S.maj.items.map(x => x.etat + x.etape).join(',') + '|' + (S.maj.redemarre ? 'r' : '');

function majProgresSurPlace() {
  const M = S.maj, dlg = $('#couche .dialogue.maj');
  if (!M || !dlg) return;
  if (M.signature !== majSignature()) { dessinerMaj(); return; }
  const it = M.items[M.courant];
  const li = it && $(`.maj-etape[data-i="${M.courant}"]`, dlg);
  if (!li) return;
  const det = $('.maj-detail', li); if (det) det.textContent = it.texte || majPhases[it.etape] || 'Préparation';
  const r = $('.rempli', li); if (r) { r.style.width = `${majPourcent(it)}%`; r.classList.toggle('indetermine', !it.total && it.etape !== 'telechargement'); }
  const ch = $('.maj-chiffres', li); if (ch) ch.textContent = majChiffres(it);
}

// Événements « installation » du programme pendant la mise à jour groupée.
function majProgres(d) {
  const M = S.maj, it = M && M.items[M.courant];
  if (!it || !d) return;
  if (d.enCours) Object.assign(it, { etape: d.etape, texte: d.texte, lu: d.lu || 0, total: d.total || 0 });
  else if (d.texte) { it.texte = d.texte; it.etape = 'fini'; if (it.m.type === 'launcher') M.redemarre = true; }
  majProgresSurPlace();
}

async function executerMajs() {
  const M = S.maj;
  M.phase = 'cours'; M.annule = false; M.redemarre = false;
  M.items.forEach(x => { if (x.etat === 'erreur') x.etat = 'attente'; x.erreur = ''; });
  for (let i = 0; i < M.items.length; i++) {
    const it = M.items[i];
    if (it.etat === 'fait') continue;
    Object.assign(it, { etat: 'encours', etape: 'recherche', texte: 'Recherche de la dernière version', lu: 0, total: 0 });
    M.courant = i;
    dessinerMaj();
    try {
      if (it.m.type === 'runner') {
        S.init = await rpc('runners.mettreAJour', { id: it.m.id });
        oublierCaches();
        it.etat = 'fait';
      } else {
        await rpc('launcher.mettreAJour');
        it.etat = 'fait'; M.redemarre = true; it.texte = 'Redémarrage…';
        dessinerMaj();
        return;   // le launcher se ferme puis se relance tout seul
      }
    } catch (e) {
      if (M.annule) { fermerCouche(); toast('Mise à jour annulée. Rien n\'a été modifié.', ''); S.maj = null; rendre(); return; }
      it.etat = 'erreur'; it.erreur = e.message || String(e);
      M.phase = 'erreur';
      dessinerMaj();
      return;
    }
  }
  M.phase = 'fini';
  M.courant = M.items.length - 1;
  dessinerMaj();
  rendre();
}

// Ouvre la fenêtre. Résout quand elle est refermée.
function fenetreMajs(liste) {
  const items = liste.slice().sort((a, b) => (a.type === 'launcher' ? 1 : 0) - (b.type === 'launcher' ? 1 : 0))
    .map(m => ({ m, etat: 'attente', etape: '', texte: '', lu: 0, total: 0, erreur: '', notes: notesPourLangue(m.notes, Langue.code) }));
  return new Promise(resoudre => {
    fermerCouche();
    const c = $('#couche');
    S.maj = { phase: 'choix', items, ouvert: new Set(), courant: 0, annule: false, redemarre: false, signature: '' };
    c.dataset.retour = '';
    c.innerHTML = `<div class="voile voile-verre"><div class="dialogue maj verre" role="dialog" aria-modal="true" aria-labelledby="maj-titre"><div class="maj-contenu"></div></div></div>`;
    const voile = c.firstElementChild, dlg = voile.firstElementChild;
    surFermeture = () => { if (S.maj && S.maj.phase !== 'cours') S.maj = null; resoudre(); };
    voile.addEventListener('mousedown', e => { if (e.target === voile && S.maj.phase !== 'cours') fermerCouche(); });
    dlg.addEventListener('click', e => {
      const b = e.target.closest('[data-maj]');
      if (!b) return;
      const M = S.maj;
      switch (b.dataset.maj) {
        case 'plus-tard': case 'fermer': fermerCouche(); break;
        case 'go': executerMajs(); break;
        case 'annuler': M.annule = true; rpc('runners.annulerInstallation').catch(() => { }); break;
        case 'notes': { const i = +b.dataset.i; M.ouvert.has(i) ? M.ouvert.delete(i) : M.ouvert.add(i); dessinerMaj(); break; }
      }
    });
    dessinerMaj();
    if (typeof Verre !== 'undefined') Verre.poser(dlg, VERRES.dialogue);
  });
}
// Pendant la mise à jour, Échap ne ferme pas la fenêtre.
document.addEventListener('keydown', e => {
  if (e.key === 'Escape' && S.maj && S.maj.phase === 'cours' && $('#couche .dialogue.maj')) { e.preventDefault(); e.stopPropagation(); }
}, true);

function attendreCouche() {
  return new Promise(ok => {
    const t = setInterval(() => { if (!$('#couche').firstElementChild) { clearInterval(t); ok(); } }, 600);
    if (!$('#couche').firstElementChild) { clearInterval(t); ok(); }
  });
}

// Propose les mises à jour trouvées, dans UNE fenêtre (runners et launcher ensemble). Jamais pendant une partie ou un test.
// « Plus tard » : on redemande au prochain lancement. `forcer` (demande du joueur) montre tout, même déjà proposé.
async function proposerMajs(liste, forcer = false) {
  if (S.majEnCours || !liste || !liste.length) return;
  if (!forcer && (S.jeu.enCours || S.tst.banc)) return;
  S.majEnCours = true;
  try {
    let l = liste.filter(m => m.auto);
    if (!forcer) l = l.filter(m => !S.majVues.has(`${m.type}:${m.id}:${m.nouvelle}`));
    if (!l.length) return;
    l.forEach(m => S.majVues.add(`${m.type}:${m.id}:${m.nouvelle}`));
    await attendreCouche();
    if (!forcer && (S.jeu.enCours || S.tst.banc)) return;
    await fenetreMajs(l);
  } finally { S.majEnCours = false; }
}
sur('majs', liste => proposerMajs(liste));
