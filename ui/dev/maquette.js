// Maquette de développement (jamais livrée) : rejoue les réponses exportées par
// « LauncherGTA6.exe --exporter » pour itérer sur l'interface dans un navigateur.
// Paramètres d'URL : ?jeu=enjeu (jeu en cours, stats simulées), ?test=encours (test automatique simulé), ?onglet=tests.
window.MAQUETTE = (() => {
  const q = new URLSearchParams(location.search);
  const ecouteurs = [];
  const emettre = (ev, data) => ecouteurs.forEach(f => f({ ev, data }));
  const lire = n => fetch(`/dev/export/${n}.json`).then(r => { if (!r.ok) throw new Error(n); return r.json(); });
  let actif = 'larp-optimisee';

  function demarrerStats() {
    let t = 0;
    setInterval(() => {
      t++;
      emettre('stats', { fps: 38 + (t % 7), ms: 25.4, draws: 9120, gpu: 98, vramMo: 9830, vramTotaleMo: 12227, watts: 131.2 });
    }, 1000);
  }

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
        i.accueilli = !q.get('bienvenue');
        if (q.get('sansSession')) i.derniereSession = null;
        // Capture publique : fond du jeu flouté (l'interface reste nette).
        if (q.get('flou')) { const s = document.createElement('style'); s.textContent = '#fond .art { filter: blur(' + q.get('flou') + 'px) saturate(1.05); transform: scale(1.12); }'; document.head.appendChild(s); }
        i.langue = q.get('lang') || localStorage.getItem('langue') || i.langue;
        if (q.get('bienvenue') === 'vide') { i.runners = []; i.dossierJeu = null; i.actif = null; }
        if (q.get('defaut')) i.runnerDefaut = { nom: 'LARP optimisée', depot: 'depre99ed/larp' };
        if (q.get('bienvenue') === 'jeu') { i.runners = []; i.actif = null; }
        if (q.get('bienvenue') === 'vide') i.fond = false;
        if (q.get('majlauncher')) i.majLauncher = { version: '1.1.0', nom: 'launcher-portable.zip' };
        // Session d'exemple, seulement pour vérifier la mise en page.
        if (q.get('session')) i.derniereSession = { runner: actif, preset: 'Qualité', fin: new Date(Date.now() - 86400000).toISOString(), dureeMin: 72, fpsMoy: 41.3, fps5: 33, plantage: q.get('session') === 'plantage' };
        return i;
      }
      case 'runner.choisir': actif = p.id; return rpc('init', {});
      case 'langue.choisir': localStorage.setItem('langue', p.langue); return rpc('init', {});
      case 'reglages.lire': { const v = await lire('reglages-' + (p.runner || actif)); v.verrou = !!q.get('jeu'); return v; }
      case 'presets.lister': return lire('presets-' + (p.runner || actif));
      case 'presets.apercu': return lire(`apercu-${p.runner || actif}-${p.id.replace(':', '-')}`).catch(() => ({ id: p.id, changements: [] }));
      case 'historique.lister': return lire('historique-' + (p.runner || actif));
      case 'tests.lister': return lire('tests');
      case 'tests.options': return lire('tests-options');
      case 'tests.lire': return lire('test-' + p.id);
      case 'fenetre.deplacer': case 'fenetre.reduire': case 'fenetre.fermer': return null;
      default: throw new Error(`Maquette : « ${m} » n'est disponible que dans le launcher.`);
    }
  }

  return { rpc, ecouter: f => ecouteurs.push(f) };
})();
