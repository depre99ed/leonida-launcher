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
S.guide = { sauv: null };   // étape « sauvegardes » du guide : { etat, a, coches, nb }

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

// Texte, boutons et détail de l'étape (arguments de etape() après le titre).
function texteSauvegardesGuide(jeu, fini, g, classeBouton) {
  if (!jeu) return ['Si tu jouais déjà avec un autre runner, ta progression peut être reprise. Trouve d\'abord le jeu.', '', ''];
  if (fini && !g) return ['Étape déjà traitée. Tu peux importer d\'autres sauvegardes depuis l\'onglet Sauvegardes.', '', ''];
  if (!g || g.etat === 'recherche') return ['Recherche des sauvegardes de tes autres runners…', '', ''];
  if (g.etat === 'rien' || (!g.a && !g.etat)) return ['Aucune sauvegarde d\'un autre runner trouvée sur ce PC : rien à reprendre.', '', ''];
  if (g.etat === 'erreur') return [`La recherche a échoué (${esc(g.erreur || '')}). Tu pourras importer tes sauvegardes plus tard, dans l'onglet Sauvegardes.`, '', ''];
  if (g.etat === 'passe') return ['Passé. Tu pourras les importer plus tard depuis l\'onglet Sauvegardes.', '', ''];
  if (g.etat === 'fait')
    return [g.differe ? 'Elles seront copiées dès que le runner sera installé.' : g.nb ? esc(plur(g.nb, 'sauvegarde importée', 'sauvegardes importées')) + '.' : g.nb === 0 ? 'Rien n\'a été importé.' : 'Import terminé.', '', ''];
  if (g.etat === 'import') return ['Import en cours…', '', ''];
  // liste
  const a = g.a;
  const lignes = a.elements.map(x => `<label class="ligne-imp">
      <input type="checkbox" data-gimp="${esc(x.id)}" data-k="gimp-${esc(x.id)}" ${g.coches.has(x.id) ? 'checked' : ''}>
      <span class="txt"><span class="nom">${esc(x.titre)}</span>
        <span class="sous num">${esc(dateJeu(x.enregistreLe))} · ${esc(tailleSauv(x.taille))} · ${esc(x.sourceLibelle)}</span></span>
      <span class="etat-imp ${x.etat === 'nouveau' || x.etat === 'plusrecent' ? 'fort' : ''}">${esc(ETATS_IMPORT[x.etat] || x.etat)}</span>
    </label>`).join('');
  const n = g.coches.size;
  return [
    `Le launcher a trouvé des sauvegardes d'autres runners sur ce PC. Rien n'est modifié dans leurs dossiers et rien n'est écrasé chez toi${a.sansCible ? ' : elles seront copiées dès que le runner sera installé' : ''}.`,
    `<button class="btn ${classeBouton} petit" data-a="guideImporter" data-k="b-gi" ${n ? '' : 'disabled'}>${n > 1 ? `Importer ${n} sauvegardes` : 'Importer'}</button>
     <button class="btn discret petit" data-a="guidePasser" data-k="b-gp">Passer</button>`,
    `<div class="liste-imp">${lignes}</div>`,
  ];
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

// Guide du premier lancement : une étape à la fois (seule l'étape en cours est active et a le
// bouton principal), et une preuve réelle à côté du runner conseillé.
function vueBienvenue() {
  const i = S.init;
  const jeu = i.dossierJeu;
  const runners = i.runners || [];
  const defaut = i.runnerDefaut;
  const r = ra();
  const g = S.guide.sauv;
  // Étape « sauvegardes » : terminée quand elle a été traitée (ici ou lors d'un lancement précédent) ou qu'il n'y a rien à reprendre.
  const sauvFini = !!jeu && (i.sauvegardesProposees || (g && ['rien', 'fait', 'passe', 'erreur'].includes(g.etat)));
  if (jeu && !sauvFini && !g) setTimeout(lancerRechercheGuide, 0);
  const courante = !jeu ? 1 : !sauvFini ? 2 : !runners.length ? 3 : 4;
  const etape = (n, fait, titre, texte, actions, plus = '') => {
    const etat = fait ? ' faite' : n === courante ? ' courante' : n > courante ? ' a-venir' : '';
    return `<div class="etape-bienvenue${etat}">
      <span class="rond">${fait ? ic('coche', 14) : n}</span>
      <div><h3>${titre}</h3><p>${texte}</p>${plus}${actions ? `<div class="boutons">${actions}</div>` : ''}</div></div>`;
  };
  const cls = n => n === courante ? 'principal' : 'discret';
  const preuve = defaut && !runners.length && jeu ? `<div class="preuve">
      <button class="preuve-image" data-a="voirPreuve" data-k="b-pv" title="Voir la comparaison"><img src="preuves/comparaison-${Langue.code === 'en' ? 'en' : 'fr'}.jpg" alt="Comparaison T2's Daddy et Causeway"></button>
      <div class="preuve-texte"><strong>37 fps contre 29</strong> avec Causeway 1.3, pour la même image.
        <span class="sous">Mesuré par le test automatique du launcher (même sauvegarde, même vue, mêmes réglages) sur RTX 5070 et i5-14600K.</span>
        <button class="lien" data-a="voirPreuve" data-k="b-pv2">Voir la comparaison</button></div>
    </div>` : '';
  const texteRunner = runners.length
    ? `${esc(nomRunner(r))}${runners.length > 1 ? ` et ${plur(runners.length - 1, 'autre')}` : ''}`
    : !jeu ? 'Le programme qui fait tourner le jeu sur PC. Trouve d\'abord le jeu.'
    : defaut ? `Le programme qui fait tourner le jeu sur PC. On conseille ${esc(defaut.nom)}, la plus rapide que nous ayons mesurée :`
    : 'Le programme qui fait tourner le jeu sur PC.';
  const actionsRunner = runners.length ? '' : `${defaut ? `<button class="btn ${cls(3)} petit" data-a="installerDefaut" data-k="b-id" ${jeu ? '' : 'disabled'}>Installer ${esc(defaut.nom)}</button>` : ''}
      <button class="btn ${defaut ? 'discret' : cls(3)} petit" data-a="ajouterRunner" data-k="b-ar" ${jeu ? '' : 'disabled'}>${defaut ? 'Un autre runner…' : 'Ajouter un runner…'}</button>`;
  return `<section class="accueil bienvenue">
    <div class="infos">
      <div class="etat-jeu"><span class="point"></span><span>Bienvenue</span></div>
      <h1 class="titre-jeu">${esc(S.init?.titreJeu || S.init?.marque || '')}</h1>
      <div class="contexte">Quatre étapes, puis tu joues.</div>
      <div class="etapes-bienvenue">
        ${etape(1, !!jeu, 'Trouve le jeu', jeu ? esc(jeu) : 'Le launcher cherche le dossier qui contient game_scarlett_master.exe sur tes disques. Les fichiers du jeu ne sont pas fournis.',
          `<button class="btn ${jeu ? 'discret' : 'principal'} petit" data-a="chercherJeu" data-k="b-cj">${jeu ? 'Chercher ailleurs' : 'Rechercher le jeu'}</button>
           <button class="btn discret petit" data-a="parcourirJeu" data-k="b-pj">Choisir le dossier…</button>`,
          typeof detailFichiersJeu === 'function' ? detailFichiersJeu() : '')}
        ${etape(2, sauvFini, 'Reprends tes sauvegardes', ...texteSauvegardesGuide(jeu, sauvFini, g, cls(2)))}
        ${etape(3, runners.length > 0, 'Installe le runner', texteRunner, actionsRunner, preuve + (!runners.length && typeof blocVerifPCCompact === 'function' ? blocVerifPCCompact() : ''))}
        ${etape(4, false, 'Règle pour ton PC', 'Un test automatique d\'environ 10 min essaie plusieurs réglages sur ton PC et garde le plus beau qui tient 30 fps.',
          `<button class="btn ${cls(4)} petit" data-a="testAuto" data-k="b-ta" ${jeu && runners.length ? '' : 'disabled'}>Trouver mes réglages</button>`)}
      </div>
    </div>
    <div class="action"><button class="btn ${courante === 4 ? 'second' : 'discret'}" data-a="terminerBienvenue" data-k="b-fin" ${jeu && runners.length ? '' : 'disabled'}>${courante === 4 ? 'Plus tard, jouer' : 'C\'est bon, jouer'}</button></div>
  </section>`;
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
  voirPreuve: () => {
    fermerCouche();
    const c = $('#couche');
    c.innerHTML = `<div class="voile visionneuse" data-reel="0"><img src="preuves/comparaison-${Langue.code === 'en' ? 'en' : 'fr'}.jpg" alt=""><p class="aide">Clic : taille réelle · Échap : fermer</p></div>`;
    const v = c.firstElementChild;
    v.addEventListener('click', () => { v.dataset.reel = v.dataset.reel === '1' ? '0' : '1'; });
  },
  parcourirJeu: () => essayer(async () => {
    const i = await rpc('jeu.parcourir');
    if (i) { S.init = i; toast('Dossier du jeu enregistré.', 'ok'); rendre(); }
  }),
  terminerBienvenue: () => essayer(async () => { S.init = await rpc('accueil.terminer'); rendre(true); }),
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
    const m = (S.init?.majs || []).find(x => x.type === 'launcher');
    if (m) proposerMajs([m], true);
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

// Fenêtre « Mise à jour disponible » : nom, version installée → nouvelle, nouveautés. Résout vrai pour « Mettre à jour ».
function fenetreMaj(m) {
  const notes = notesPourLangue(m.notes, Langue.code);
  const garde = m.type === 'launcher'
    ? 'Le launcher redémarre tout seul. Tes runners, réglages, tests et sauvegardes ne sont pas touchés.'
    : 'Tes sauvegardes, ton cache de shaders et tes réglages sont gardés. L\'ancienne version n\'est pas gardée.';
  return dialogue({
    titre: 'Mise à jour disponible', large: true,
    html: `<div class="maj-tete"><strong>${esc(m.nom)}</strong><span class="num">${esc(m.installee || '')} → ${esc(m.nouvelle)}${m.taille ? ` · ${esc(taille(m.taille))}` : ''}</span></div>
      <div class="titre-section">Nouveautés</div>
      ${notes.length ? `<ul class="notes-maj">${notes.map(n => `<li>${esc(n)}</li>`).join('')}</ul>` : '<p class="aide">Pas de notes pour cette version.</p>'}
      <p class="aide maj-garde">${esc(garde)}</p>`,
    boutons: [{ l: 'Plus tard' }, { l: 'Mettre à jour', cls: 'principal', v: 'ok', defaut: true }],
  });
}

function attendreCouche() {
  return new Promise(ok => {
    const t = setInterval(() => { if (!$('#couche').firstElementChild) { clearInterval(t); ok(); } }, 600);
    if (!$('#couche').firstElementChild) { clearInterval(t); ok(); }
  });
}

async function lancerMaj(m) {
  if (m.type === 'runner') return ACTIONS.majRunner({ dataset: { id: m.id } });
  S.ins = { etape: 'telechargement', texte: 'Préparation' };
  fenetreProgres();
  try { await rpc('launcher.mettreAJour'); }
  catch (e) { S.ins = null; fermerCouche(); toast(e.message, 'err'); }
}

// Propose les mises à jour trouvées, une fenêtre à la fois (le launcher d'abord). Jamais pendant une partie ou un test.
async function proposerMajs(liste, forcer = false) {
  if (S.majEnCours || !liste || !liste.length) return;
  if (!forcer && (S.jeu.enCours || S.tst.banc)) return;
  S.majEnCours = true;
  try {
    const l = liste.filter(m => m.auto).sort((a, b) => (a.type === 'launcher' ? 0 : 1) - (b.type === 'launcher' ? 0 : 1));
    for (const m of l) {
      const cle = `${m.type}:${m.id}:${m.nouvelle}`;
      if (!forcer && S.majVues.has(cle)) continue;
      S.majVues.add(cle);
      await attendreCouche();
      if (!forcer && (S.jeu.enCours || S.tst.banc)) return;
      const r = await fenetreMaj(m);
      if (r) { await lancerMaj(m); if (m.type === 'launcher') return; }
    }
  } finally { S.majEnCours = false; }
}
sur('majs', liste => proposerMajs(liste));
