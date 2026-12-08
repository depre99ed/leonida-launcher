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
  const liste = fichiers && fichiers.length > 1
    ? `<div class="formulaire-ligne"><span class="libelle">Fichier</span><div class="radios">${fichiers.map((f, i) =>
        `<label class="radio"><input type="radio" name="fichier" value="${i}" ${i === 0 ? 'checked' : ''}><span>${esc(f.nom)}${f.taille ? ` <span class="sous">· ${taille(f.taille)}</span>` : ''}${i === 0 ? ' <span class="sous">· conseillé pour ce PC</span>' : ''}</span></label>`).join('')}</div></div>`
    : fichiers && fichiers.length === 1 ? `<label>Fichier<span class="lecture">${esc(fichiers[0].nom)}${fichiers[0].taille ? ` · ${taille(fichiers[0].taille)}` : ''}</span></label>` : '';
  const r = await dialogue({
    titre: 'Installer ce runner', large: true, texte: source,
    html: `<div class="formulaire">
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
    </div></div>`;
}

function bandeauMajLauncher() {
  const m = S.init?.majLauncher;
  if (!m) return '';
  return `<div class="bandeau maj-launcher"><span class="point attente"></span><span>${esc(S.init.marque)} ${esc(m.version)} est disponible.</span>
    <button class="btn second petit" data-a="majLauncher" data-k="ml">Mettre à jour et redémarrer</button></div>`;
}

/* ===================== bienvenue (premier lancement) ===================== */
function besoinBienvenue() {
  const i = S.init;
  return i && (!i.accueilli || !i.runners.length || !i.dossierJeu) && !S.jeu.enCours && !S.tst.banc;
}

function vueBienvenue() {
  const i = S.init;
  const jeu = i.dossierJeu;
  const runners = i.runners || [];
  const defaut = i.runnerDefaut;
  const etape = (n, fait, titre, texte, actions) => `<div class="etape-bienvenue${fait ? ' faite' : ''}">
      <span class="rond">${fait ? ic('coche', 14) : n}</span>
      <div><h3>${titre}</h3><p>${texte}</p>${actions ? `<div class="boutons">${actions}</div>` : ''}</div></div>`;
  const r = ra();
  return `<section class="accueil bienvenue">
    <div class="infos">
      <div class="etat-jeu"><span class="point"></span><span>Bienvenue</span></div>
      <h1 class="titre-jeu">Grand Theft Auto VI</h1>
      <div class="contexte">Trois étapes, puis tu joues.</div>
      <div class="etapes-bienvenue">
        ${etape(1, !!jeu, 'Le jeu', jeu ? esc(jeu) : 'Le launcher cherche le dossier qui contient game_scarlett_master.exe sur tes disques. Les fichiers du jeu ne sont pas fournis.',
          `<button class="btn ${jeu ? 'discret' : 'principal'} petit" data-a="chercherJeu" data-k="b-cj">${jeu ? 'Chercher ailleurs' : 'Rechercher le jeu'}</button>
           <button class="btn discret petit" data-a="parcourirJeu" data-k="b-pj">Choisir le dossier…</button>`)}
        ${etape(2, runners.length > 0, 'Le runner', runners.length ? `${esc(nomRunner(r))}${runners.length > 1 ? ` et ${plur(runners.length - 1, 'autre')}` : ''}` : 'Le programme qui fait tourner le jeu sur PC.',
          runners.length ? '' : `${defaut ? `<button class="btn principal petit" data-a="installerDefaut" data-k="b-id">Installer ${esc(defaut.nom)} (conseillé)</button>` : ''}
            <button class="btn ${defaut ? 'discret' : 'principal'} petit" data-a="ajouterRunner" data-k="b-ar">Ajouter un runner…</button>`)}
        ${etape(3, false, 'Les réglages', 'Un test automatique d\'environ 10 min essaie plusieurs réglages sur ton PC et garde le plus beau qui tient 30 fps.',
          `<button class="btn ${jeu && runners.length ? 'second' : 'discret'} petit" data-a="testAuto" data-k="b-ta" ${jeu && runners.length ? '' : 'disabled'}>Trouver mes réglages</button>`)}
      </div>
    </div>
    <div class="action"><button class="btn second" data-a="terminerBienvenue" data-k="b-fin" ${jeu && runners.length ? '' : 'disabled'}>C'est bon, jouer</button></div>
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
  parcourirJeu: () => essayer(async () => {
    const i = await rpc('jeu.parcourir');
    if (i) { S.init = i; toast('Dossier du jeu enregistré.', 'ok'); rendre(); }
  }),
  terminerBienvenue: () => essayer(async () => { S.init = await rpc('accueil.terminer'); rendre(true); }),
  majRunner: el => essayer(async () => {
    S.ins = { etape: 'recherche', texte: 'Recherche de la dernière version' };
    fenetreProgres();
    try {
      S.init = await rpc('runners.mettreAJour', { id: el.dataset.id });
      oublierCaches();
      toast('Runner mis à jour. L\'ancienne version est gardée à côté.', 'ok');
    } finally { S.ins = null; fermerCouche(); rendre(); }
  }),
  majLauncher: async () => {
    const r = await dialogue({
      titre: 'Mettre à jour le launcher ?', texte: 'Le launcher télécharge la nouvelle version, se ferme et redémarre tout seul. Tes runners, configs, tests et sauvegardes ne sont pas touchés ; l\'ancienne version reste dans « ancienne-version ».',
      boutons: [{ l: 'Plus tard' }, { l: 'Mettre à jour', cls: 'principal', v: 'ok', defaut: true }],
    });
    if (r) essayer(() => rpc('launcher.mettreAJour'));
  },
});
