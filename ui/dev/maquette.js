// Maquette de développement (jamais livrée) : rejoue les réponses exportées par
// « Leonida.exe --exporter » pour itérer sur l'interface dans un navigateur.
// Paramètres d'URL : ?jeu=enjeu (jeu en cours, stats simulées), ?test=encours (test automatique simulé), ?onglet=tests.
window.MAQUETTE = (() => {
  const q = new URLSearchParams(location.search);
  const ecouteurs = [];
  const emettre = (ev, data) => ecouteurs.forEach(f => f({ ev, data }));
  const lire = n => fetch(`/dev/export/${n}.json`).then(r => { if (!r.ok) throw new Error(n); return r.json(); });
  let actif = q.get('t2') ? 't2s-daddy' : 'larp-optimisee';   // ?t2=1 : le runner « T2's Daddy » de l'export (ui/dev/export/*-t2s-daddy.json)
  // ?demo=1 : quatre runners factices avec des tailles de caches (page Runners). ?lentcache=1 : calcul des tailles étalé (captures).
  const GO = 1073741824, MO = 1048576;
  const noms = {};
  const tailles = {
    'larp-optimisee': { shaders: Math.round(11.6 * GO), autres: 118 * MO, fichiersShaders: 112440, fichiersAutres: 5 },
    'larp-origine': { shaders: Math.round(10.08 * GO), autres: Math.round(0.11 * GO), fichiersShaders: 140262, fichiersAutres: 5 },
    'causeway-1.3': { shaders: Math.round(2.8 * GO), autres: 0, fichiersShaders: 31870, fichiersAutres: 0 },
  };
  const runnersDemo = () => [
    { id: 'larp-optimisee', nom: "T2's Daddy", version: '1.2.3-t2.4', saveur: 'NVIDIA', dossier: 'D:\\Games\\LARP Launcher\\T2sDaddy', installe: true, maj: '1.2.3-t2.5', majAuto: true, journal: true, plantages: true, outils: [], testable: true },
    { id: 'larp-origine', nom: "LARP d'origine", version: '1.2.3', saveur: 'NVIDIA', dossier: 'D:\\Games\\LARP Launcher - Test', installe: true, maj: null, majAuto: false, journal: true, plantages: true, outils: [], testable: true },
    { id: 'causeway-1.3', nom: 'Causeway', version: '1.3', saveur: null, dossier: 'D:\\Games\\Causeway 1.3', installe: true, maj: null, majAuto: false, journal: true, plantages: false, outils: ['Fenêtre de Causeway'], testable: false },
    { id: 'larp-ancien', nom: 'LARP 1.2.1', version: '1.2.1', saveur: 'AMD', dossier: 'E:\\Anciens\\LARP 1.2.1', installe: false, maj: null, majAuto: false, journal: false, plantages: false, outils: [], testable: false },
  ].map(r => ({ ...r, nomOrigine: r.nom, nom: noms[r.id] || r.nom, renomme: !!noms[r.id], actif: r.id === actif, type: 'larp' }));
  let jeuTrouve = null;   // ?bienvenue=vide : devient un dossier quand on clique « Rechercher le jeu »

  function demarrerStats() {
    let t = 0;
    setInterval(() => {
      t++;
      emettre('stats', { fps: 38 + (t % 7), ms: 25.4, draws: 9120, gpu: 98, vramMo: 9830, vramTotaleMo: 12227, watts: 131.2 });
    }, 1000);
  }


  // ?t2=1 : le runner actif est « T2's Daddy » (réglages du launcher.ini rangés par catégorie, comme les envoie Reglages.Vue).
  function vueT2() {
    const o = (v, l) => ({ v, l });
    const d = (cle, nom, desc, valeur, options, plus = {}) => ({ cle, nom, desc, valeur, options, prochain: true, ...plus });
    const non = [o('', 'Par défaut (non)'), o('1', 'Oui')];
    return {
      runner: 'larp-optimisee', verrou: !!q.get('jeu'), t2: true,
      essentiels: [
        { titre: 'Image', reglages: [{ fichier: 'lancement', cle: 'LARP_DLSS_PRESET' }] },
        { titre: 'Affichage', reglages: [{ fichier: 'lancement', cle: 'LARP_DISPLAY_MODE' }, { fichier: 'lancement', cle: 'LARP_NO_TEARING' }] },
      ],
      fichiers: [{
        id: 'lancement', nom: 'Lancement', format: 'kv', chemin: 'D:\Games\LARP Launcher - Test\launcher.ini', existe: true,
        sections: [
          { id: 'image', nom: 'Image', reglages: [
            d('LARP_DLSS_PRESET', 'Modèle DLSS', "Modèle d'IA qui agrandit l'image (DLSS, NVIDIA). K par défaut (le plus rapide au banc, même image) ; M (DLSS 4.5) est un peu plus lourd ; J est plus léger ; L vise Ultra performance. Sans effet sans DLSS.", '', [o('', 'Par défaut (K)'), o('J', 'J'), o('K', 'K'), o('L', 'L'), o('M', 'M')]),
            d('LARP_DISPLAY_MODE', "Mode d'affichage", "Plein écran sans bordure ou fenêtre. Alt+Entrée bascule aussi en jeu.", 'borderless', [o('', 'Par défaut'), o('borderless', 'Sans bordure'), o('windowed', 'Fenêtré')]),
            d('LARP_NO_TEARING', "Anti-pulsation de l'image", "Corrige une pulsation de luminosité vue sur certains écrans. Coût : plus de FreeSync ou G-SYNC, et jusqu'à une image de délai en plus.", '1', non),
            d('LARP_DLSSG_MVEC_SCALE', "Vecteurs de mouvement (génération d'images DLSS)", "Essai : donne à DLSS les vecteurs de mouvement en échelle normalisée. Pas encore comparé en jeu : à tester avec la génération d'images active.", '', [o('', 'Par défaut (pixels)'), o('normalized', 'Normalisée')], { experimental: true }),
          ] },
          { id: 'performance', nom: 'Performance', reglages: [
            d('LARP_BARRIERS', 'Barrières de la carte graphique', "Retire des attentes inutiles entre étapes de la carte, pour gagner des images par seconde. Non validé : si l'image se corrompt ou que le jeu plante, remets sur Non.", 'dedup', [o('', 'Par défaut (non)'), o('dedup', 'Doublons seulement'), o('targeted', 'Ciblé'), o('all', 'Toutes')], { experimental: true }),
            d('LARP_RECORD_PRIORITY', 'Priorité des fils de préparation', "Monte la priorité des fils qui préparent les commandes graphiques. Utile seulement quand le processeur limite les images par seconde ; peut gêner le reste du PC.", '', [o('', 'Par défaut (haute)'), o('above', 'Au-dessus de la normale'), o('0', 'Non')]),
            d('LARP_REFLEX_SLEEP', 'Attente Reflex avant chaque image', "Oui par défaut : réduit le délai manette-écran. Non peut donner un peu plus de débit, mais jusqu'à une image de délai en plus. Non testé sous Windows.", '', [o('', 'Par défaut (oui)'), o('0', 'Non')]),
            d('LARP_ROOT_CONSTANTS', 'Shaders : constantes racines (#3458)', "Interrupteur du correctif #3458, en cours d'ajout au runner. Nom et valeurs à confirmer : sans effet tant que le runner ne les lit pas.", '', [o('', 'Par défaut (celui du runner)'), o('1', 'Oui'), o('0', 'Non')], { experimental: true, aConfirmer: true }),
          ] },
          { id: 'stabilite', nom: 'Stabilité', reglages: [
            d('LARP_ALLOCATOR_LIFE', 'Recyclage de la mémoire des commandes', "Stoppe la mémoire graphique qui gonfle au fil d'une longue partie (+0,8 Go par 15 min sans, stable avec). Effet mesuré sur AMD sous Linux seulement.", '', [o('', 'Par défaut (oui, 256)'), o('0', 'Non')]),
          ] },
          { id: 'sauvegardes', nom: 'Sauvegardes', reglages: [
            d('LARP_SAVE_ASSIST', 'Assistant de sauvegarde', "Un combo manette (LB + RB + croix bas, 1 s) ou une touche demande une sauvegarde au jeu, qui t'en propose une si tu n'en as pas fait depuis un moment.", '1', [o('', 'Par défaut (non)'), o('1', 'Activé'), o('observe', 'Observer seulement')]),
            d('LARP_SAVE_KEY', 'Touche de sauvegarde', "Équivalent clavier du combo manette. F5 à F10 sont déjà pris par le jeu : le runner retombe alors sur F11.", '', [o('', 'Par défaut (F11)'), o('F12', 'F12'), o('none', 'Aucune')]),
          ] },
          { id: 'radio', nom: 'Radio Spotify', reglages: [
            d('LARP_SPOTIFY', 'Radio Spotify', "Joue ta musique Spotify dans la radio du jeu. L'appli Spotify doit être installée et connectée sur ce PC ; aucun compte développeur n'est nécessaire.", '1', [o('', 'Non'), o('1', 'Oui')]),
            d('LARP_SPOTIFY_SOURCE', 'Musique à jouer', "Vide : tes titres likés. Sinon colle le lien d'une playlist Spotify (open.spotify.com/playlist/… ou spotify:playlist:…) : le launcher l'enregistre sous la forme spotify:playlist:identifiant.", 'spotify:playlist:37i9dQZF1DXcBWIGoYBM5M', null, { libre: true, placeholder: 'Titres likés' }),
            d('LARP_SPOTIFY_SHUFFLE', 'Lecture aléatoire', "Mélange l'ordre des titres de la radio.", '', [o('', 'Non'), o('1', 'Oui')]),
            d('LARP_SPOTIFY_STATION', 'Station du jeu à remplacer', "Numéro de la station de radio du jeu que Spotify remplace. Vide : à choisir en jeu.", '', null, { libre: true, placeholder: 'À choisir en jeu' }),
          ] },
          { id: 'avance', nom: 'Avancé', reglages: [
            d('LARP_CARD_TIMES', 'Temps de chaque passe graphique', "Écrit dans le journal le temps de la carte pour chaque passe graphique. Pour diagnostiquer un ralentissement ; peut coûter un peu de performance.", '', non),
          ] },
        ],
      }],
    };
  }

  // Panneau F9 simulé (menu_style.ini du runner) : ?f9=defaut (fichier absent), ?f9=sombre.
  const f9 = { actif: true, coin: 'top-left', x: 0, y: 0, echelle: 100, items: ['fps', 'fg', 'ms', 'low1', 'gpu', 'watts', 'vram'], fond: '#16181d', opacite: 85, texte: '#f2f3f5' };
  if (q.get('f9') === 'bas') Object.assign(f9, { coin: 'bottom-right', x: -24, y: -16, echelle: 120, items: ['fps', 'ms', 'gpu_temp', 'ram', 'clock'], fond: 'none', texte: '#4cc38a' });
  const panneau = () => ({
    dispo: true, verrou: !!q.get('jeu'), existe: q.get('f9') !== 'defaut', runner: 'larp-optimisee',
    chemin: 'D:\Games\LARP Launcher - Test\Larp\data\7952987A\menu_style.ini', ...JSON.parse(JSON.stringify(f9)),
  });

  async function rpc(m, p) {
    switch (m) {
      case 'init': {
        const i = await lire('init');
        i.runners.forEach(r => { r.actif = r.id === actif; });
        i.actif = actif;
        if (q.get('jeu')) {
          i.jeu = { enCours: true, etape: q.get('jeu'), runnerId: actif, depuis: new Date(Date.now() - 23 * 60000).toISOString() };
          demarrerStats();
        }
        if (q.get('test')) {
          i.banc = { enCours: true, id: 'simule', progression: { texte: 'Essai 2 sur 4 · B · Causeway · mesure immobile', plus: { fps: 31, gpu: 97, cpu: 34, reste: 20, total: 45, devant: true } } };
          let s = 20;
          setInterval(() => { s = s > 0 ? s - 1 : 45; emettre('banc', { enCours: true, id: 'simule', texte: 'Essai 2 sur 4 · B · Causeway · mesure immobile', plus: { fps: 29 + (s % 5), gpu: 96, cpu: 33, reste: s, total: 45, devant: true } }); }, 1000);
        }
        if (q.get('onglet')) setTimeout(() => window.allerA(q.get('onglet')), 300);
        if (q.get('vue')) setTimeout(() => { S.tst.vue = q.get('vue'); rendre(); }, 900);
        if (q.get('bas')) setTimeout(() => document.querySelectorAll('.defile').forEach(d => { d.style.scrollBehavior = 'auto'; d.scrollTop = 1e5; }), 1600);
        if (q.get('demo')) { i.runners = runnersDemo(); i.dossierJeu = 'D:\\Games\\Jeu\\game'; i.fond = false; }
        i.accueilli = !q.get('bienvenue');
        // Nom du jeu : lu dans ses fichiers par le vrai launcher ; la maquette n'en affiche aucun (?titre=… pour en essayer un).
        i.marque = 'T2 Launcher'; i.titreJeu = q.get('titre') || null;
        if (q.get('sansSession')) i.derniereSession = null;
        // Capture publique : fond du jeu flouté (l'interface reste nette).
        if (q.get('flou')) { const s = document.createElement('style'); s.textContent = '#fond .art { filter: blur(' + q.get('flou') + 'px) saturate(1.05); transform: scale(1.12); }'; document.head.appendChild(s); }
        i.langue = q.get('lang') || localStorage.getItem('langue') || i.langue;
        if (q.get('bienvenue')) i.dossierJeu = q.get('bienvenue') === 'vide' ? jeuTrouve : 'D:\\Games\\Jeu\\game';
        if (q.get('bienvenue') === 'vide') { i.runners = []; i.actif = null; }
        if (q.get('defaut')) i.runnerDefaut = { nom: "T2's Daddy", depot: 'depre99ed/t2s-daddy' };
        if (q.get('bienvenue') === 'jeu') { i.runners = []; i.actif = null; }
        if (q.get('bienvenue') === 'vide') i.fond = !!jeuTrouve;   // le jeu est « trouvé » pendant le guide : le fond doit apparaître sans relancer
        // ?maj=launcher | runner | deux : fenêtre « Mise à jour disponible » (notes écrites comme celles des vraies releases).
        if (q.get('maj')) {
          const l = { type: 'launcher', id: 'launcher', nom: 'T2 Launcher', installee: '1.1.3', nouvelle: '1.2.0', auto: true, taille: 65800000,
            notes: "## T2 Launcher 1.2.0\n\n**Nouveautés · What's new**\n- Mises à jour automatiques du launcher et des runners, avec les nouveautés avant d'installer · Automatic updates for the launcher and the runners, with the release notes shown first.\n- Les sauvegardes d'un autre runner se reprennent dès le premier lancement · Saves from another runner are picked up on first launch.\n- Réglages > Presets : bouton « Trouver les meilleurs réglages » · Settings > Presets: a « Find the best settings » button.\n\n**Installer · Install:** décompresser l'archive.\n`Leonida.exe` SHA-256 : `46D9148D…`" };
          const r = { type: 'runner', id: actif, nom: "T2's Daddy", installee: '1.2.3-t2.3', nouvelle: '1.2.3-t2.4', auto: true, taille: 135482683,
            notes: "## T2's Daddy 1.2.3-t2.4\n\n- Radio Spotify dans les réglages du launcher\n- Spotify radio in the launcher settings\n- Priorité des fils de préparation et recyclage de la mémoire remis en option\n- Preparation thread priority and memory recycling are options again\n- Modèle DLSS par défaut : K\n- DLSS model default: K\n" };
          i.majs = q.get('maj') === 'launcher' ? [l] : q.get('maj') === 'runner' ? [r] : [r, l];
        }
        if (q.get('majlauncher')) i.majLauncher = { version: '1.1.0', nom: 'launcher-portable.zip' };
        // Session d'exemple, seulement pour vérifier la mise en page.
        if (q.get('session')) i.derniereSession = { runner: actif, preset: 'Qualité', fin: new Date(Date.now() - 86400000).toISOString(), dureeMin: 72, fpsMoy: 41.3, fps5: 33, plantage: q.get('session') === 'plantage' };
        return i;
      }
      case 'runners.renommer': {
        const r = runnersDemo().find(x => x.id === p.id);
        const nom = (p.nom || '').trim();
        if (nom.length > 40) throw new Error('Nom trop long (40 caractères au plus).');
        if (!nom || (r && nom === r.nomOrigine)) delete noms[p.id]; else noms[p.id] = nom;
        return rpc('init', {});
      }
      case 'caches.mesurer': {
        await new Promise(r => setTimeout(r, q.get('lentcache') ? 3500 : 500));
        const t = tailles[p.runner];
        return t ? { runner: p.runner, dossier: 'D:\\x\\cache', existe: true, supprimable: true, ...t } : { runner: p.runner, existe: false, supprimable: false, shaders: 0, autres: 0, fichiersShaders: 0, fichiersAutres: 0 };
      }
      case 'caches.supprimer': {
        if (q.get('jeu')) throw new Error('Ferme le jeu (et attends la fin des tests ou de la préparation des shaders) avant de supprimer un cache.');
        await new Promise(r => setTimeout(r, q.get('lentcache') ? 5000 : 1200));
        const t = tailles[p.runner], k = p.type === 'shaders' ? 'shaders' : 'autres', kf = p.type === 'shaders' ? 'fichiersShaders' : 'fichiersAutres';
        const liberes = t[k]; t[k] = 0; t[kf] = 0;
        return { runner: p.runner, type: p.type, liberes, fichiers: 1000, echecs: 0 };
      }
      case 'jeu.rechercher': {
        emettre('jeu.recherche', { phase: 'connus', dossiers: 0, trouves: [] });
        await new Promise(r => setTimeout(r, +(q.get('lentjeu') || 900)));
        return [{ chemin: 'D:/Games/Jeu/game', source: 'Dossiers habituels', octets: 98 * GO, courant: false }];
      }
      case 'pc.verifier': return {
        global: 'ok', resume: 'Ce PC convient pour jouer.',
        points: [
          { groupe: 'Carte graphique', titre: 'Carte graphique', valeur: 'NVIDIA GeForce RTX 5070', verdict: 'ok', detail: '' },
          { groupe: 'Carte graphique', titre: 'Mémoire vidéo', valeur: '12 Go', verdict: 'ok', detail: '' },
          { groupe: 'Mémoire', titre: 'Mémoire vive', valeur: '16 Go', verdict: 'limite', detail: 'Peu de marge : ferme les autres programmes avant de jouer.' },
        ],
        recommandation: { texteBuild: 'Build NVIDIA', texteProfil: 'Profil Équilibré', notes: [] },
      };
      case 'jeu.verifierFichiers': return { verdict: 'ok', titre: 'Complets', tailleOctets: 98 * GO, nbFichiers: 61240, controles: [{ verdict: 'ok', libelle: 'Programme du jeu', detail: '' }, { verdict: 'ok', libelle: 'Archives', detail: '' }] };
      case 'jeu.chercher': await new Promise(r => setTimeout(r, 600)); return ['D:/Games/jeu/game'];
      case 'jeu.choisir': jeuTrouve = p.dossier; return rpc('init', {});
      case 'runner.choisir': actif = p.id; return rpc('init', {});
      case 'langue.choisir': localStorage.setItem('langue', p.langue); return rpc('init', {});
      case 'reglages.lire': {
        // ?t2=1 : la vraie réponse du launcher pour T2's Daddy (onglets du menu F10), exportée avec --exporter ; à défaut, la vue simulée.
        if (q.get('t2')) { try { const v = await lire('reglages-t2s-daddy' + ((q.get('lang') || localStorage.getItem('langue')) === 'en' ? '-en' : '')).catch(() => lire('reglages-t2s-daddy')); v.verrou = !!q.get('jeu'); return v; } catch { return vueT2(); } }
        const v = await lire('reglages-' + (p.runner || actif)); v.verrou = !!q.get('jeu'); return v; }
      case 'musique.choisirDossier': return 'D:\\Musique\\Mes titres';
      case 'musique.ouvrirDossier': return p.dossier || 'D:\\T2sDaddy\\bin\\musique';
      case 'panneau.lire': return panneau();
      case 'panneau.ecrire': {
        const { runner, ...v } = p;
        if (q.get('jeu')) throw new Error('Le jeu tourne : ferme-le avant de changer les réglages (le menu F10 réécrit ces fichiers).');
        Object.assign(f9, v);
        return panneau();
      }
      case 'presets.lister': return lire('presets-' + (p.runner || actif));
      case 'presets.apercu': return lire(`apercu-${p.runner || actif}-${p.id.replace(':', '-')}`).catch(() => ({ id: p.id, changements: [] }));
      case 'historique.lister': if (q.get('t2')) return [];
        return lire('historique-' + (p.runner || actif));
      case 'launcher.mettreAJour': case 'runners.mettreAJour': {
        const nom = m === 'launcher.mettreAJour' ? 'leonida-launcher-1.2.0-portable.zip' : "t2s-daddy-v1.2.3-t2.4-windows-FULL.zip";
        const total = 135482683;
        const lent = +(q.get('lent') || 350);   // ?lent=4000 : ralentit le téléchargement simulé (captures)
        for (let k = 1; k <= 6; k++) {
          emettre('installation', { enCours: true, etape: 'telechargement', texte: `Téléchargement de ${nom}`, lu: total * k / 6, total }); await new Promise(r => setTimeout(r, lent));
          if (q.get('majerreur') === m.split('.')[0] && k === 3) { emettre('installation', { enCours: false, etape: 'fini', texte: '' }); throw new Error('Impossible de joindre github.com (délai dépassé).'); }   // ?majerreur=runners | launcher
        }
        emettre('installation', { enCours: true, etape: 'remplacement', texte: 'Installation de la nouvelle version' }); await new Promise(r => setTimeout(r, 500));
        emettre('installation', { enCours: false, etape: 'fini', texte: 'Terminé' });
        return m === 'launcher.mettreAJour' ? null : rpc('init', {});
      }
      case 'tests.lister': return lire('tests');
      case 'tests.options': return lire('tests-options');
      case 'tests.lire': return lire('test-' + p.id);
      case 'fenetre.deplacer': case 'fenetre.reduire': case 'fenetre.fermer': return null;
      default:
        if (m.startsWith('sauvegardes.') && window.MAQUETTE_SAUV) return window.MAQUETTE_SAUV.rpc(m, p);
        throw new Error(`Maquette : « ${m} » n'est disponible que dans le launcher.`);
    }
  }

  return { rpc, ecouter: f => ecouteurs.push(f) };
})();
