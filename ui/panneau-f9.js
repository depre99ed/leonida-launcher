'use strict';
/* Réglages > Panneau F9 (runners « T2's Daddy ») : le bandeau de mesures du jeu (touche F9), réglé dans
   <données>\7952987A\menu_style.ini comme le fait le menu F10. Jeu fermé seulement.
   Contrat : outils-dev\contrat-menu.md. Chargé après app.js. */

S.f9 = { runner: null, d: null, b: null, erreur: null, saisie: {}, saisieTexte: {} };

const F9_DEFAUT = { actif: false, coin: 'top-left', x: 0, y: 0, echelle: 100, items: ['fps', 'fg', 'ms', 'low1', 'gpu', 'watts', 'vram'], fond: '#16181d', opacite: 85, texte: '#f2f3f5' };
const F9_COINS = ['top-left', 'top-center', 'top-right', 'middle-left', 'center', 'middle-right', 'bottom-left', 'bottom-center', 'bottom-right'];
const F9_COINS_NOM = {
  'top-left': 'Haut gauche', 'top-center': 'Haut centre', 'top-right': 'Haut droite',
  'middle-left': 'Milieu gauche', 'center': 'Centre', 'middle-right': 'Milieu droite',
  'bottom-left': 'Bas gauche', 'bottom-center': 'Bas centre', 'bottom-right': 'Bas droite',
};
// Mesures : nom FR / EN, et un exemple pour l'aperçu (l = libellé court, v = valeur).
const F9_ITEMS = {
  fps: { fr: 'Images par seconde', en: 'Frames per second', l: 'FPS', v: () => '87' },
  fg: { fr: 'Génération d\'images', en: 'Frame generation', l: 'FG', v: () => 'x2' },
  ms: { fr: 'Temps par image', en: 'Frame time', l: 'MS', v: () => nf1.format(11.5) },
  low1: { fr: '1 % bas', en: '1% low', l: '1%', v: () => '64' },
  gpu: { fr: 'Charge de la carte graphique', en: 'GPU load', l: 'GPU', v: () => '98 %' },
  watts: { fr: 'Consommation de la carte', en: 'GPU power', l: 'W', v: () => '131' },
  vram: { fr: 'Mémoire vidéo', en: 'Video memory', l: 'VRAM', v: () => `${nf1.format(9.8)} ${Langue.code === 'en' ? 'GB' : 'Go'}` },
  gpu_temp: { fr: 'Température de la carte', en: 'GPU temperature', l: 'TEMP', v: () => '71 °C' },
  cpu: { fr: 'Charge du processeur', en: 'CPU load', l: 'CPU', v: () => '34 %' },
  ram: { fr: 'Mémoire vive', en: 'System memory', l: 'RAM', v: () => `${nf1.format(18.2)} ${Langue.code === 'en' ? 'GB' : 'Go'}` },
  clock: { fr: 'Heure', en: 'Clock', l: '', v: () => '22:41' },
  session: { fr: 'Durée de la partie', en: 'Play time', l: 'SESSION', v: () => '0:23' },
};
const F9_TOUS = Object.keys(F9_ITEMS);
const nomItemF9 = id => F9_ITEMS[id][Langue.code === 'en' ? 'en' : 'fr'];

// Même palette que le menu du jeu.
const F9_PALETTE = [
  ['#f2f3f5', 'Blanc', 'White'], ['#9aa0a6', 'Gris', 'Grey'], ['#0b0b0c', 'Noir', 'Black'], ['#16181d', 'Gris foncé', 'Dark grey'],
  ['#ff3d8b', 'Rose', 'Pink'], ['#f05d5e', 'Rouge', 'Red'], ['#ff8a3d', 'Orange', 'Orange'], ['#e8b54a', 'Jaune', 'Yellow'],
  ['#4cc38a', 'Vert', 'Green'], ['#3dd6e8', 'Cyan', 'Cyan'], ['#4c8dff', 'Bleu', 'Blue'], ['#a970ff', 'Violet', 'Purple'],
];
const RX_HEX = /^#[0-9a-fA-F]{6}$/;

/* ===================== données ===================== */
const vueDepuis = d => ({ actif: d.actif, coin: d.coin, x: d.x, y: d.y, echelle: d.echelle, items: [...d.items], fond: d.fond, opacite: d.opacite, texte: d.texte });
const memeF9 = (a, b) => a.actif === b.actif && a.coin === b.coin && a.x === b.x && a.y === b.y && a.echelle === b.echelle
  && a.items.join() === b.items.join() && a.fond === b.fond && a.opacite === b.opacite && a.texte === b.texte;
const changementsF9 = () => {
  const { d, b } = S.f9;
  if (!d || !b) return 0;
  return ['actif', 'coin', 'x', 'y', 'echelle', 'fond', 'opacite', 'texte'].filter(k => d[k] !== b[k]).length + (d.items.join() !== b.items.join() ? 1 : 0);
};
const saisieValideF9 = () => Object.values(S.f9.saisie).every(v => v !== false) && (!S.f9.b || S.f9.b.items.length > 0);

async function chargerPanneau() {
  const r = ra();
  if (!r) return;
  try {
    const d = await rpc('panneau.lire', { runner: r.id });
    const ancien = S.f9.runner === r.id ? S.f9.d : null;
    const inchange = ancien && JSON.stringify(ancien) === JSON.stringify(d);
    S.f9.runner = r.id;
    S.f9.d = d;
    S.f9.erreur = null;
    if (!inchange || !S.f9.b) { S.f9.b = d.dispo ? vueDepuis(d) : null; S.f9.saisie = {}; }
  } catch (e) { S.f9.erreur = e.message; }
  if (S.onglet === 'reglages' && (S.reg.sous === 'f9' || S.reg.sous === 'o:interface')) rendre();
}

/* ===================== aperçu ===================== */
function rgba(hex, op) {
  const n = parseInt(hex.slice(1), 16);
  return `rgba(${n >> 16 & 255}, ${n >> 8 & 255}, ${n & 255}, ${op / 100})`;
}

// Le bandeau lui-même, à la taille de 1080p (échelle 100 % = 1) ; l'aperçu le réduit.
function bandeauF9(b) {
  const cellules = b.items.map(id => {
    const it = F9_ITEMS[id];
    return `<span class="f9-c">${it.l ? `<span class="f9-l">${esc(it.l)}</span>` : ''}<span class="f9-v">${esc(it.v())}</span></span>`;
  }).join('');
  const fond = b.fond === 'none' ? 'transparent' : rgba(b.fond, b.opacite);
  return `<div class="f9-bande${b.fond === 'none' ? ' sans-fond' : ''}" style="--f9-texte:${b.texte};background:${fond}">${cellules || '<span class="f9-c f9-l">—</span>'}</div>`;
}

const ANCRES_F9 = {
  'top-left': 'left:0;top:0;', 'top-center': 'left:50%;top:0;transform:translateX(-50%);', 'top-right': 'right:0;top:0;',
  'middle-left': 'left:0;top:50%;transform:translateY(-50%);', 'center': 'left:50%;top:50%;transform:translate(-50%,-50%);', 'middle-right': 'right:0;top:50%;transform:translateY(-50%);',
  'bottom-left': 'left:0;bottom:0;', 'bottom-center': 'left:50%;bottom:0;transform:translateX(-50%);', 'bottom-right': 'right:0;bottom:0;',
};

function apercuF9(b) {
  // Un écran 1920 x 1080 réduit à 224 px de large : position, décalage et taille respectent les proportions du jeu.
  const k = 200 / 1920;
  const pos = ANCRES_F9[b.coin] || ANCRES_F9['top-left'];
  const decalage = `margin-left:${b.x}px;margin-top:${b.y}px;`;
  return `<div class="f9-apercu" aria-label="Aperçu du panneau">
    <div class="f9-ecran" aria-hidden="true"><div class="f9-monde" style="transform:scale(${k.toFixed(5)})">
      <div class="f9-pos" style="${pos}${decalage}"><div style="zoom:${b.echelle / 100}">${b.actif ? bandeauF9(b) : ''}</div></div>
    </div></div>
    <div class="f9-zoom" aria-hidden="true"><div class="f9-zoom-in" style="zoom:${b.echelle / 100}">${bandeauF9(b)}</div></div>
    <div class="f9-etat">${b.actif ? '' : 'Panneau éteint : il ne s\'affiche pas en jeu.'}</div>
  </div>`;
}

function reajusterApercuF9() {
  const z = $('.f9-zoom'), zi = $('.f9-zoom-in');
  if (!z || !zi) return;
  zi.style.transform = '';
  const k = Math.min(1, (z.clientWidth - 4) / Math.max(1, zi.scrollWidth));
  zi.style.transform = k < 1 ? `scale(${k.toFixed(3)})` : '';
  zi.style.transformOrigin = 'left center';
}

// Mise à jour sans reconstruire la page (curseurs en cours de glissement, saisie).
function majApercuF9() {
  const a = $('.f9-apercu');
  if (!a) return;
  a.outerHTML = apercuF9(S.f9.b);
  reajusterApercuF9();
}

/* ===================== vue ===================== */
function ligneSimpleF9(nom, desc, ctrl) {
  return `<div class="reglage"><div><div class="nom">${nom}</div>${desc ? `<div class="desc">${desc}</div>` : ''}</div><div class="ctrl">${ctrl}</div></div>`;
}
const blocF9 = (nom, desc, corps) => `<div class="reglage large"><div><div class="nom">${nom}</div>${desc ? `<div class="desc">${desc}</div>` : ''}</div><div class="ctrl-large">${corps}</div></div>`;

function pastillesCouleurF9(champ, valeur, permettreAucun) {
  const sw = [
    ...(permettreAucun ? [`<button class="pastille-couleur aucun" data-a="f9couleur" data-champ="${champ}" data-v="none" data-k="f9-${champ}-none" aria-pressed="${valeur === 'none'}" title="Aucun" aria-label="Aucun"></button>`] : []),
    ...F9_PALETTE.map(([hex, fr, en]) => {
      const nom = Langue.code === 'en' ? en : fr;
      return `<button class="pastille-couleur" style="--c:${hex}" data-a="f9couleur" data-champ="${champ}" data-v="${hex}" data-k="f9-${champ}-${hex.slice(1)}" aria-pressed="${valeur === hex}" title="${esc(nom)}" aria-label="${esc(nom)}"></button>`;
    }),
  ].join('');
  const texte = S.f9.saisieTexte?.[champ] ?? (valeur === 'none' ? '' : valeur);
  const invalide = S.f9.saisie[champ] === false;
  return `<div class="couleurs">${sw}
    <input class="champ hex${invalide ? ' invalide' : ''}" type="text" spellcheck="false" maxlength="7" placeholder="#RRGGBB" value="${esc(texte)}" data-a="f9hex" data-champ="${champ}" data-k="f9hex-${champ}" aria-label="Code couleur (#RRGGBB)">
  </div>${invalide ? '<div class="erreur-champ">Code invalide : #RRGGBB (6 chiffres ou lettres de a à f).</div>' : ''}`;
}

function listeItemsF9(b) {
  const choisis = b.items, autres = F9_TOUS.filter(id => !choisis.includes(id));
  const ligne = (id, i, coche) => `<div class="f9-item${coche ? '' : ' off'}">
    <label class="case-a-cocher"><input type="checkbox" data-a="f9item" data-id="${id}" data-k="f9i-${id}" ${coche ? 'checked' : ''} ${S.f9.d.verrou ? 'disabled' : ''}><span>${esc(nomItemF9(id))}</span></label>
    ${coche ? `<span class="f9-ordre"><button class="btn discret petit" data-a="f9monter" data-id="${id}" data-k="f9h-${id}" aria-label="Monter" title="Monter" ${i === 0 ? 'disabled' : ''}>${ic('haut', 14)}</button>
      <button class="btn discret petit" data-a="f9descendre" data-id="${id}" data-k="f9b-${id}" aria-label="Descendre" title="Descendre" ${i === choisis.length - 1 ? 'disabled' : ''}>${ic('bas', 14)}</button></span>` : ''}
  </div>`;
  return `<div class="f9-items">${choisis.map((id, i) => ligne(id, i, true)).join('')}${autres.length && choisis.length ? '<div class="f9-sep"></div>' : ''}${autres.map(id => ligne(id, 0, false)).join('')}</div>
    ${choisis.length ? '' : '<div class="erreur-champ">Choisis au moins une mesure.</div>'}`;
}

// integre : le bloc dans l'onglet Interface de T2's Daddy (sections « Panneau de performances », « Position et taille »,
// « Panneau F9 » ; la barre Appliquer et le bandeau « jeu en cours » sont ceux de la page).
function corpsPanneau(integre) {
  const F = S.f9;
  if (F.erreur) return vide('Lecture impossible', F.erreur);
  if (!F.d || F.runner !== ra()?.id) { if (ra() && !F.enCours) { F.enCours = true; setTimeout(() => chargerPanneau().finally(() => { F.enCours = false; }), 0); } return `<div class="vide">Lecture du panneau…</div>`; }
  const d = F.d;
  if (!d.dispo) return vide('Pas de panneau F9', d.raison || '');
  const b = F.b;
  const off = d.verrou ? 'disabled' : '';
  const note = d.existe ? '' : `<div class="bandeau">${ic('fichier')}<span>Le fichier de style n'existe pas encore : il sera créé à ta première modification.</span></div>`;
  const verrou = d.verrou && !integre ? `<div class="bandeau">${ic('cadenas')}<span>Le jeu tourne : le panneau est en lecture seule jusqu'à sa fermeture.</span></div>` : '';
  const n = changementsF9();
  const barre = n && !integre ? `<div class="barre-appliquer"><span class="compte">${plur(n, 'changement')} non ${n > 1 ? 'appliqués' : 'appliqué'}</span>
      <button class="btn discret" data-a="f9annuler" data-k="f9-ann">Annuler</button>
      <button class="btn principal" data-a="f9appliquer" data-k="f9-app" ${d.verrou || !saisieValideF9() || !b.items.length ? 'disabled' : ''}>Appliquer</button></div>` : '';
  const interrupteur = `<div class="segments" role="group" aria-label="Panneau F9">${[[false, 'Éteint'], [true, 'Allumé']].map(([v, l]) =>
    `<button data-a="f9actif" data-v="${v}" data-k="f9-actif-${v}" aria-pressed="${b.actif === v}" ${off}>${l}</button>`).join('')}</div>`;
  const ancres = `<div class="ancres" role="group" aria-label="Position">${F9_COINS.map(c =>
    `<button data-a="f9coin" data-v="${c}" data-k="f9-coin-${c}" aria-pressed="${b.coin === c}" title="${esc(F9_COINS_NOM[c])}" aria-label="${esc(F9_COINS_NOM[c])}" ${off}><i></i></button>`).join('')}</div>`;
  const nombre = (champ, v, lib) => `<label class="nombre"><span>${lib}</span><input class="champ" type="number" step="10" min="-4000" max="4000" value="${v}" data-a="f9num" data-champ="${champ}" data-k="f9n-${champ}" ${off}></label>`;
  const taille = `<div class="curseur"><input type="range" min="50" max="200" step="10" value="${b.echelle}" style="--p:${((b.echelle - 50) / 150 * 100).toFixed(1)}%" data-a="f9echelle" data-k="f9-ech" aria-label="Taille" ${off}>
      <span class="valeur num" data-f9="echelle">${b.echelle} %</span></div>`;
  const opacite = `<div class="curseur"><input type="range" min="0" max="100" step="5" value="${b.opacite}" style="--p:${b.opacite}%" data-a="f9opacite" data-k="f9-op" aria-label="Opacité du fond" ${off} ${b.fond === 'none' ? 'disabled' : ''}>
      <span class="valeur num" data-f9="opacite">${b.opacite} %</span></div>`;
  const position = `${blocF9('Position', 'Où le bandeau se place sur l\'écran.', ancres)}
    ${ligneSimpleF9('Décalage', 'Pour l\'éloigner du bord, en pixels à 1080p. Positif : vers la droite et vers le bas.', `<div class="nombres">${nombre('x', b.x, 'Horizontal')}${nombre('y', b.y, 'Vertical')}</div>`)}
    ${ligneSimpleF9('Taille', 'De 50 % à 200 %, par pas de 10.', taille)}`;
  const enJeu = ligneSimpleF9('Panneau en jeu', 'Le bandeau de mesures que la touche F9 ouvre ou ferme en jeu.', interrupteur);
  return `${verrou}${note}${apercuF9(b)}
    <div class="f9-corps ${d.verrou ? 'verrou' : ''}">
    ${integre
      ? `<div class="titre-section">Panneau de performances</div>${enJeu}<div class="titre-section">Position et taille</div>${position}<div class="titre-section">Panneau F9</div>`
      : `<div class="titre-section">Affichage</div>${enJeu}${position}<div class="titre-section">Mesures affichées</div>`}
    ${blocF9('Mesures et ordre', 'Coche ce que tu veux voir ; les flèches changent l\'ordre, de gauche à droite.', listeItemsF9(b))}
    ${integre ? '' : '<div class="titre-section">Couleurs</div>'}
    ${blocF9('Fond', 'Une couleur de la palette, un code libre, ou aucun fond.', pastillesCouleurF9('fond', b.fond, true))}
    ${ligneSimpleF9('Opacité du fond', b.fond === 'none' ? 'Sans effet : le fond est sur Aucun.' : 'De 0 % (transparent) à 100 %.', opacite)}
    ${blocF9('Texte', 'La couleur des chiffres et des libellés.', pastillesCouleurF9('texte', b.texte, false))}
    <div class="boutons" style="padding-top:20px"><button class="btn discret" data-a="f9defaut" data-k="f9-def" ${off}>Remettre les valeurs par défaut</button></div>
    </div>${barre}`;
}

/* ===================== actions ===================== */
function annulerF9() { S.f9.b = vueDepuis(S.f9.d); S.f9.saisie = {}; S.f9.saisieTexte = {}; }
async function ecrireF9() {
  S.f9.d = await rpc('panneau.ecrire', { runner: ra().id, ...S.f9.b });
  S.f9.b = vueDepuis(S.f9.d);
  S.f9.saisie = {}; S.f9.saisieTexte = {};
}
function poserF9(champ, v) {
  S.f9.b[champ] = v;
}

Object.assign(ACTIONS, {
  f9actif: el => { poserF9('actif', el.dataset.v === 'true'); rendre(); },
  f9coin: el => { poserF9('coin', el.dataset.v); rendre(); },
  f9couleur: el => { const c = el.dataset.champ; poserF9(c, el.dataset.v); delete S.f9.saisie[c]; S.f9.saisieTexte = { ...S.f9.saisieTexte, [c]: undefined }; rendre(); },
  f9item: () => { },
  f9monter: el => { const l = S.f9.b.items, i = l.indexOf(el.dataset.id); if (i > 0) { [l[i - 1], l[i]] = [l[i], l[i - 1]]; rendre(); } },
  f9descendre: el => { const l = S.f9.b.items, i = l.indexOf(el.dataset.id); if (i >= 0 && i < l.length - 1) { [l[i + 1], l[i]] = [l[i], l[i + 1]]; rendre(); } },
  f9defaut: () => { S.f9.b = { ...F9_DEFAUT, items: [...F9_DEFAUT.items] }; S.f9.saisie = {}; S.f9.saisieTexte = {}; rendre(); },
  f9annuler: () => { annulerF9(); rendre(); },
  f9appliquer: () => essayer(async () => {
    await ecrireF9();
    toast("Panneau F9 enregistré. Il s'applique au prochain affichage en jeu.", 'ok');
    rendre();
  }),
});

document.addEventListener('input', e => {
  const el = e.target, a = el.dataset && el.dataset.a;
  if (!a || !a.startsWith('f9') || !S.f9.b) return;
  if (a === 'f9echelle') {
    S.f9.b.echelle = +el.value;
    el.style.setProperty('--p', `${((el.value - 50) / 150 * 100).toFixed(1)}%`);
    $('[data-f9="echelle"]').textContent = `${el.value} %`;
    majApercuF9();
  } else if (a === 'f9opacite') {
    S.f9.b.opacite = +el.value;
    el.style.setProperty('--p', `${el.value}%`);
    $('[data-f9="opacite"]').textContent = `${el.value} %`;
    majApercuF9();
  } else if (a === 'f9num') {
    const n = Math.round(Number(el.value));
    if (el.value.trim() !== '' && Number.isFinite(n)) { S.f9.b[el.dataset.champ] = Math.max(-4000, Math.min(4000, n)); majApercuF9(); }
  } else if (a === 'f9hex') {
    const c = el.dataset.champ;
    let t = el.value.trim();
    if (t && t[0] !== '#') t = '#' + t;
    S.f9.saisieTexte = { ...S.f9.saisieTexte, [c]: el.value };
    if (RX_HEX.test(t)) { S.f9.b[c] = t.toLowerCase(); delete S.f9.saisie[c]; rendre(); }
    else if (t === '' || t === '#') { delete S.f9.saisie[c]; el.classList.remove('invalide'); }
    else { S.f9.saisie[c] = false; el.classList.add('invalide'); const bt = $('[data-a="f9appliquer"]') || $('[data-a="appliquer"]'); if (bt) bt.disabled = true; }
  }
});

document.addEventListener('change', e => {
  const el = e.target, a = el.dataset && el.dataset.a;
  if (!a || !a.startsWith('f9') || !S.f9.b) return;
  if (a === 'f9item') {
    const l = S.f9.b.items, id = el.dataset.id;
    if (el.checked) { if (!l.includes(id)) l.push(id); } else { const i = l.indexOf(id); if (i >= 0) l.splice(i, 1); }
    rendre();
  } else if (a === 'f9echelle' || a === 'f9opacite' || a === 'f9num') rendre();
  else if (a === 'f9hex' && S.f9.saisie[el.dataset.champ] === false) rendre();
});

// Le jeu se ferme ou démarre : relire (le verrou change).
sur('jeu', () => { if (S.onglet === 'reglages' && S.reg.sous === 'f9') essayer(chargerPanneau); });

// Après chaque rendu de la page, remettre l'aperçu à l'échelle.
const rendreAvantF9 = rendre;
rendre = function (...a) { rendreAvantF9(...a); if (S.onglet === 'reglages' && S.reg.sous === 'f9') reajusterApercuF9(); };
