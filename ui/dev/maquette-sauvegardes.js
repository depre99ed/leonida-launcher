// Maquette de l'onglet Sauvegardes (jamais livrée) : réponses simulées des commandes « sauvegardes.* ».
// Paramètres d'URL : ?onglet=sauvegardes · ?sauv=vide | erreur | lent | jeu | premier
window.MAQUETTE_SAUV = (() => {
  const q = new URLSearchParams(location.search);
  const sauv = q.get('sauv');
  const attendre = ms => new Promise(r => setTimeout(r, ms));
  const il = min => new Date(Date.now() - min * 60000).toISOString();

  // Vignettes simulées : aplats sombres, sans image du jeu.
  const vignette = (a, b) => 'data:image/svg+xml,' + encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" width="320" height="180"><rect width="320" height="180" fill="${a}"/><rect y="118" width="320" height="62" fill="${b}"/><circle cx="238" cy="62" r="20" fill="#e9e9ec" fill-opacity=".55"/></svg>`);
  const V = [vignette('#1f2430', '#14161c'), vignette('#2a2320', '#17130f'), vignette('#1d2a27', '#101716'), vignette('#2b2230', '#16111a')];

  const auto = [
    ['a227', 12, '(Auto) BuckMe', 'game', 332400, V[0], true],
    ['a226', 41, '(Auto) BuckMe', 'combo', 331200, V[1]],
    ['a225', 95, '(Auto) BuckMe', 'game', 330800, null],
    ['a224', 130, '(Auto) BuckMe', 'prompt', 329900, V[2]],
    ['a223', 190, '(Auto) BuckMe', 'game', 329100, V[3]],
    ['a222', 260, '(Auto) BuckMe', 'game', 328800, null],
    ['a221', 1500, '(Auto) BuckMe', 'game', 321000, V[0]],
  ];
  const manuel = [
    ['m14', 300, 'BuckMe', 'game', 344496, V[1], true],
    ['m13', 4400, 'BuckMe', 'importee', 340200, null],
  ];
  const etat = { epingles: new Set(['a226', 'a224']), reglages: { assistant: true, minutes: 15, touche: 'F11' }, importe: false };

  const version = (e, c) => ({
    id: `${c}/${e[0]}`, titre: e[2], enregistreLe: il(e[1]), version: +e[0].slice(1), source: e[3],
    epingle: etat.epingles.has(e[0]), vignette: e[5], taille: e[4], actuelle: !!e[6],
  });

  function lister() {
    const reglages = { ...etat.reglages };
    if (sauv === 'vide') return { etat: 'ok', runner: { id: 'larp', nom: 'LARP' }, jeuEnCours: false, evenements: false, reglages, derniere: null, emplacements: [] };
    return {
      etat: 'ok', runner: { id: 'larp', nom: 'LARP' }, cle: 'Larp-3fa2c1d9', jeuEnCours: !!(sauv === 'jeu' || q.get('jeu')), evenements: true, reglages,
      derniere: { enregistreLe: il(12), titre: '(Auto) BuckMe', conteneur: 'SARC0015' },
      emplacements: [
        { conteneur: 'SARC0015', genre: 'auto', titre: '(Auto) BuckMe', versions: auto.map(e => version(e, 'SARC0015')) },
        { conteneur: 'SARC0000', genre: 'manuel', titre: 'BuckMe', versions: manuel.map(e => version(e, 'SARC0000')) },
        { conteneur: 'Player', genre: 'profil', titre: 'Player', versions: [version(['p26', 300, 'Player', 'game', 2012, null, true], 'Player')] },
      ],
    };
  }

  const apercu = () => ({
    id: 'apercu1', sources: 3, stockage: true,
    elements: [
      { id: 'c1', conteneur: 'SARC0015', genre: 'auto', titre: '(Auto) BuckMe', enregistreLe: il(95), sourceLibelle: 'Causeway', sourceChemin: 'C:\\Users\\moi\\AppData\\Roaming\\Causeway\\data', etat: 'plusrecent', version: 231, taille: 335800, coche: true, autres: 1 },
      { id: 'c2', conteneur: 'SARC0001', genre: 'manuel', titre: 'Avant la banque', enregistreLe: il(2880), sourceLibelle: 'Victory', sourceChemin: 'C:\\Users\\moi\\AppData\\Local\\victory\\data', etat: 'nouveau', version: 8, taille: 301200, coche: true, autres: 0 },
      { id: 'c3', conteneur: 'SARC0000', genre: 'manuel', titre: 'BuckMe', enregistreLe: il(300), sourceLibelle: 'Causeway', sourceChemin: 'C:\\Users\\moi\\AppData\\Roaming\\Causeway\\data', etat: 'identique', version: 14, taille: 344496, coche: false, autres: 0 },
      { id: 'c4', conteneur: 'Player', genre: 'profil', titre: 'Player', enregistreLe: il(9000), sourceLibelle: 'Victory', sourceChemin: 'C:\\Users\\moi\\AppData\\Local\\victory\\data', etat: 'plusancien', version: 20, taille: 2012, coche: false, autres: 0 },
      { id: 'c5', conteneur: 'SettingsProfileSettings', genre: 'reglages', titre: 'SettingsProfileSettings', enregistreLe: il(600), sourceLibelle: 'Causeway', sourceChemin: 'C:\\Users\\moi\\AppData\\Roaming\\Causeway\\data', etat: 'plusrecent', version: 21, taille: 7340, coche: false, autres: 0 },
    ],
  });

  async function rpc(m, p, qq) {
    switch (m) {
      case 'sauvegardes.lister':
        if (sauv === 'erreur') { await attendre(300); throw new Error('Accès refusé : D:\\Games\\Launcher\\Larp\\data\\7952987A\\saves'); }
        if (sauv === 'lent') await attendre(60000);
        await attendre(250);
        return lister();
      case 'sauvegardes.reglages':
        Object.assign(etat.reglages, p.assistant != null ? { assistant: !!p.assistant } : {}, p.minutes != null ? { minutes: p.minutes } : {});
        return { ...etat.reglages };
      case 'sauvegardes.epingler':
        if (p.epingle) etat.epingles.add(p.id.split('/')[1]); else etat.epingles.delete(p.id.split('/')[1]);
        return null;
      case 'sauvegardes.restaurer':
        await attendre(700);
        return { ok: true };
      case 'sauvegardes.apercu':
        await attendre(1200);
        return sauv === 'vide' ? { id: 'a0', sources: 0, stockage: false, elements: [] } : apercu();
      case 'sauvegardes.parcourir':
        await attendre(500);
        return apercu();
      case 'sauvegardes.importer':
        await attendre(1000);
        return { importees: p.ids.map(id => ({ conteneur: id, titre: id, version: 232 })), echecs: [], stockage: p.stockage ? 3 : 0, sauvegarde: 'donnees\\sauvegardes\\Larp-3fa2c1d9\\_avant-import-20261208-190000' };
      case 'sauvegardes.premierLancement':
        return sauv === 'premier' && !etat.importe ? (etat.importe = true, apercu()) : null;
      case 'sauvegardes.guide': {
        // ?bienvenue=vide | jeu : aucun runner → l'import est différé ; ?sauv=vide : rien à reprendre.
        await attendre(900);
        if (sauv === 'erreur') throw new Error('Accès refusé au dossier des sauvegardes.');
        if (sauv === 'vide') return { id: 'a0', sources: 0, stockage: false, elements: [], sansCible: false };
        return { ...apercu(), sansCible: q.get('bienvenue') !== 'runner' };
      }
      case 'sauvegardes.differer': return { applique: false };
      case 'sauvegardes.guideTermine': return null;
      case 'sauvegardes.oublier':
        return null;
    }
    throw new Error(`Maquette : « ${m} » n'est disponible que dans le launcher.`);
  }

  return { rpc };
})();
