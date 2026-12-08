'use strict';
/* Diagnostic de plantage (cause probable, correctif, rapport) et préparation des shaders.
   Chargé après installation.js. Points d'accroche dans app.js : diagAlerte(s) (alerte de plantage de
   l'accueil) et diagBoutons(r) (actions d'un runner). Tout le reste vit ici. */

S.shaders = {};     // dernier état du cache de shaders lu, par runner
S.prepa = null;     // préparation en cours : { runner, texte, pct, ecoule, total, ecrits }
const propositionsShaders = {};

const CERTITUDES = {
  code: 'Vérifié dans le code du runner',
  doc: 'Documenté par les mainteneurs du runner',
  hypo: 'Hypothèse, non vérifiée',
};

const minSec = s => `${Math.floor(s / 60)}:${String(Math.round(s) % 60).padStart(2, '0')}`;

/* ===================== points d'accroche d'app.js ===================== */
function diagAlerte(s) {
  const cause = s.cause ? `<span class="sous-alerte">Cause probable : ${esc(s.cause)}</span>` : '';
  return `${cause}<button class="lien" data-a="diagnostic" data-runner="${esc(s.runner)}" data-id="${esc(s.diagnostic || '')}" data-k="voir-diagnostic">Voir le diagnostic</button>`;
}

function diagBoutons(r) {
  const e = S.shaders[r.id];
  const point = e && e.propose ? '<span class="point attente" title="À préparer"></span>' : '';
  return `<button class="btn discret petit" data-a="diagnostic" data-runner="${esc(r.id)}" data-k="rg-${esc(r.id)}">Diagnostic</button>
    <button class="btn discret petit" data-a="shaders" data-runner="${esc(r.id)}" data-k="rs-${esc(r.id)}">Shaders${point}</button>`;
}

ACTIONS.diagnostic = el => ouvrirDiagnostic(el.dataset.runner || ra()?.id, el.dataset.id || '');
ACTIONS.shaders = el => ouvrirShaders(el.dataset.runner || ra()?.id);

/* ===================== couche commune ===================== */
function poserCouche(classe, etiquette, html) {
  const c = $('#couche');
  const retour = c.dataset.retour || (document.activeElement && document.activeElement.dataset ? document.activeElement.dataset.k || '' : '');
  fermerCouche();
  if (retour) c.dataset.retour = retour;
  c.innerHTML = `<div class="voile"><div class="dialogue ${classe}" role="dialog" aria-modal="true" aria-label="${esc(etiquette)}">${html}</div></div>`;
  const voile = c.firstElementChild;
  voile.addEventListener('mousedown', e => { if (e.target === voile && classe.indexOf('shaders-prog') < 0) fermerCouche(null); });
  return voile.firstElementChild;
}

/* ===================== diagnostic ===================== */
async function ouvrirDiagnostic(runner, id) {
  poserCouche('diag', 'Diagnostic', `<h2>Diagnostic du plantage</h2><p class="diag-sous">Analyse des journaux…</p>`);
  let d;
  try { d = await rpc('diag.lire', { runner, id }); }
  catch (e) { fermerCouche(); toast(e.message, 'err'); return; }
  S.diag = { d, runner, id };
  dessinerDiagnostic();
}

function actionsHtml(cause, i) {
  return (cause.actions || []).map((a, j) =>
    `<button class="btn second petit" data-act="${i}.${j}">${esc(a.libelle)}</button>`).join('');
}

function causeHtml(c, i) {
  const preuves = (c.preuves || []).map(p => `<li>${esc(p)}</li>`).join('');
  return `<section class="diag-cause">
    <div class="diag-tete"><h3>${esc(c.titre)}</h3><span class="diag-certitude" title="${esc(c.source || '')}">${esc(CERTITUDES[c.certitude] || CERTITUDES.hypo)}</span></div>
    <p>${esc(c.explication)}</p>
    <span class="diag-etiquette">Que faire</span>
    <p class="diag-solution">${esc(c.solution)}</p>
    ${preuves ? `<ul class="diag-preuves">${preuves}</ul>` : ''}
    ${(c.actions || []).length ? `<div class="boutons">${actionsHtml(c, i)}</div>` : ''}
  </section>`;
}

function dessinerDiagnostic() {
  const { d, runner } = S.diag;
  const code = d.codeHex ? `<span class="num">${esc(d.codeHex)}</span>${d.codeNom ? ` <span class="num">${esc(d.codeNom)}</span>` : ''}` : '';
  const sous = [
    d.runnerNom ? `<span>${esc(d.runnerNom)}</span>` : '',
    d.codeHex ? `<span>Code de sortie</span> ${code}` : '<span>Code de sortie inconnu</span>',
    d.gpuNom ? `<span>${esc(d.gpuNom)}</span>` : '',
  ].filter(Boolean).join('<span class="sep"> · </span>');
  const causes = (d.causes || []).slice(0, 4);
  const corps = causes.length
    ? causes.map(causeHtml).join('')
    : `<div class="vide"><strong>Aucun plantage récent</strong>Les journaux de ce runner ne montrent ni arrêt anormal ni cause connue.</div>`;
  const extrait = (d.extrait || []).length
    ? `<details class="diag-extrait"><summary>Dernières lignes du journal</summary><pre>${esc(d.extrait.join('\n'))}</pre></details>` : '';
  const dlg = poserCouche('diag', 'Diagnostic', `
    <h2>Diagnostic du plantage</h2>
    <p class="diag-sous">${sous}</p>
    <div class="diag-corps">${corps}${extrait}</div>
    <p class="diag-rapport" hidden></p>
    <div class="boutons"><button class="btn discret" data-d="fermer">Fermer</button><button class="btn principal" data-d="rapport" data-defaut="1">Créer un rapport</button></div>`);
  dlg.addEventListener('click', e => {
    const b = e.target.closest('button');
    if (!b) return;
    if (b.dataset.d === 'fermer') fermerCouche();
    else if (b.dataset.d === 'rapport') creerRapport(b);
    else if (b.dataset.act) {
      const [i, j] = b.dataset.act.split('.').map(Number);
      lancerActionDiag(causes[i].actions[j], runner);
    }
  });
  $('[data-d="rapport"]', dlg).focus();
}

async function creerRapport(b) {
  const { d, runner } = S.diag;
  b.disabled = true;
  try {
    const r = await rpc('diag.rapport', { runner, id: d.id || '' });
    const ligne = $('.diag-rapport');
    if (ligne) {
      ligne.hidden = false;
      ligne.innerHTML = `<span>Rapport créé dans le dossier de données du launcher :</span> <span class="num">${esc(String(r.chemin).split(/[\\/]/).pop())}</span>. <span>Il n'est envoyé nulle part : joins-le toi-même à ton ticket.</span>`;
    }
  } catch (e) { toast(e.message, 'err'); }
  b.disabled = false;
}

async function lancerActionDiag(a, runner) {
  if (a.id === 'shaders') { ouvrirShaders(runner); return; }
  if (a.confirmation) {
    const r = await dialogue({
      titre: a.admin ? 'Autorisation administrateur' : 'Confirmer', texte: a.confirmation,
      boutons: [{ l: 'Annuler', defaut: true }, { l: a.libelle, cls: a.id === 'vider-blobs' ? 'danger' : 'principal', v: 'ok' }],
    });
    if (!r) { dessinerDiagnostic(); return; }
  }
  try {
    const res = await rpc('diag.action', { runner, action: a.id, param: a.param || null });
    if (res && res.message) toast(res.message, res.ok ? 'ok' : (res.annule ? '' : 'err'));
    else if (res && res.liberesMo != null) toast(`${nf0.format(res.liberesMo)} Mo libérés.`, 'ok');
    // Un réglage changé peut changer le diagnostic : on le relit.
    if (a.id === 'nvprofile' || a.id === 'vider-blobs') return ouvrirDiagnostic(runner, S.diag.id);
  } catch (e) { toast(e.message, 'err'); }
}

/* ===================== shaders : état ===================== */
async function ouvrirShaders(runner) {
  poserCouche('diag', 'Shaders', `<h2>Shaders</h2><p class="diag-sous">Lecture du cache…</p>`);
  let e;
  try { e = await rpc('shaders.etat', { runner }); }
  catch (x) { fermerCouche(); toast(x.message, 'err'); return; }
  S.shaders[e.runner] = e;
  dessinerShaders(e);
}

function dessinerShaders(e) {
  const ligne = (k, v) => `<div><dt>${k}</dt><dd>${v}</dd></div>`;
  const grille = [
    ligne('Cache des shaders', `${e.complet ? '' : '<span>Plus de</span> '}<span class="num">${taille(e.octets)}</span>`),
    ligne('Shaders compilés', `<span class="num">${nf0.format(e.blobs)}</span>`),
    ligne('Dernière préparation', e.derniere ? `<span>${esc(quand(e.derniere))}</span>` : '<span>Jamais depuis le launcher</span>'),
    ligne('Dernière écriture du cache', e.ecriture ? `<span>${esc(quand(e.ecriture))}</span>` : '<span>—</span>'),
    ligne('Liste des pipelines connus', e.liste ? `<span>${esc(quand(e.liste))}</span>` : '<span>—</span>'),
    ligne('Caches d\'anciennes versions du pilote', e.anciens ? `<span class="num">${taille(e.anciensOctets)}</span>` : '<span>Aucun</span>'),
  ].join('');
  let etat = '';
  if (!e.supporte) etat = `<p>${esc(e.raison)}</p>`;
  else if (e.propose) etat = `<p class="diag-alerte"><span class="point attente"></span><span>${esc(e.pourquoi)}</span></p>`;
  const peutPreparer = e.supporte && !e.jeuEnCours && !e.enCours;
  const raisonBloquee = e.supporte && e.jeuEnCours ? '<p>Ferme le jeu pour préparer les shaders.</p>' : '';
  const dlg = poserCouche('diag', 'Shaders', `
    <h2>Shaders</h2>
    <p class="diag-sous">${esc(e.nom)}</p>
    <div class="diag-corps">
      <dl class="diag-grille">${grille}</dl>
      ${etat}${raisonBloquee}
      ${e.supporte ? `<p>Le moteur compile à l'avance les shaders que tes parties précédentes ont listés, puis se ferme tout seul. Une fenêtre du jeu s'ouvre un moment : ne la ferme pas. Compte de quelques minutes à plus de dix selon ton PC. Sans liste d'une partie précédente, la préparation couvre surtout le menu ; le reste est listé pendant ta première partie.</p>` : ''}
    </div>
    <div class="boutons"><button class="btn discret" data-d="fermer">Fermer</button>
      ${e.dossier ? '<button class="btn discret" data-d="cache">Ouvrir le dossier du cache</button>' : ''}
      ${e.supporte ? `<button class="btn principal" data-d="preparer" ${peutPreparer ? '' : 'disabled'}>Préparer les shaders</button>` : ''}</div>`);
  dlg.addEventListener('click', ev => {
    const b = ev.target.closest('button');
    if (!b || b.disabled) return;
    if (b.dataset.d === 'fermer') fermerCouche();
    else if (b.dataset.d === 'cache') rpc('diag.action', { runner: e.runner, action: 'dossier-cache' }).catch(x => toast(x.message, 'err'));
    else if (b.dataset.d === 'preparer') preparerShaders(e.runner);
  });
  const p = $('[data-d="preparer"]:not([disabled])', dlg) || $('[data-d="fermer"]', dlg);
  p.focus();
}

/* ===================== shaders : préparation ===================== */
function fenetrePrepa() {
  const p = S.prepa;
  if (!p) return;
  const c = $('#couche');
  let d = $('.dialogue.shaders-prog', c);
  if (!d) {
    d = poserCouche('progres shaders-prog', 'Préparation des shaders', `
      <h2>Préparation des shaders</h2><p class="etape-prepa"></p>
      <div class="progression"><div class="piste"><div class="rempli" style="width:0%"></div></div></div>
      <p class="chiffres-prepa aide"></p>
      <p class="aide">Une fenêtre du jeu s'ouvre un moment et se ferme toute seule. Ne lance pas le jeu pendant ce temps.</p>
      <div class="boutons"><button class="btn discret" data-d="annuler">Annuler</button></div>`);
    $('[data-d="annuler"]', d).addEventListener('click', () => rpc('shaders.annuler').catch(() => { }));
  }
  $('.etape-prepa', d).textContent = p.texte || 'Démarrage du moteur';
  const r = $('.rempli', d);
  r.style.width = p.pct != null ? `${(p.pct * 100).toFixed(1)}%` : '30%';
  r.classList.toggle('indetermine', p.pct == null);
  const morceaux = [`<span class="num">${minSec(p.ecoule || 0)}</span>`];
  if (p.ecrits) morceaux.push(`<span class="num">${nf0.format(p.ecrits)}</span> <span>shaders écrits</span>`);
  if (p.total) morceaux.push(`<span class="num">${nf0.format(p.total)}</span> <span>pipelines à préparer</span>`);
  $('.chiffres-prepa', d).innerHTML = morceaux.join('<span class="sep"> · </span>');
}

sur('shaders', d => {
  if (!S.prepa || d.runner !== S.prepa.runner || !d.enCours) return;
  Object.assign(S.prepa, d);
  fenetrePrepa();
});

async function preparerShaders(runner) {
  if (S.prepa) return;
  S.prepa = { runner, texte: 'Démarrage du moteur', pct: null, ecoule: 0 };
  fenetrePrepa();
  try {
    const r = await rpc('shaders.preparer', { runner });
    S.prepa = null;
    fermerCouche();
    if (r && r.annule) toast('Préparation annulée. Ce qui est déjà écrit est gardé.');
    else toast(r.texte, 'ok');
  } catch (e) {
    S.prepa = null;
    fermerCouche();
    await dialogue({ titre: 'La préparation a échoué', texte: e.message, large: true, boutons: [{ l: 'Fermer', defaut: true }] });
  }
  delete S.shaders[runner];
  verifierShaders(false);
}

/* ===================== propositions ===================== */
// Lit l'état du cache du runner utilisé (en silence) pour afficher le point « à préparer » dans la page Runners.
async function verifierShaders(proposer) {
  const r = ra();
  if (!r || !r.installe || S.jeu.enCours || S.prepa) return;
  let e;
  try { e = await rpc('shaders.etat', { runner: r.id }); } catch { return; }
  S.shaders[r.id] = e;
  if (S.onglet === 'runners' && !$('#couche').firstElementChild) rendre();
  if (!proposer || !e.supporte || !e.propose || e.jeuEnCours || propositionsShaders[r.id] === e.pourquoi) return;
  if ($('#couche').firstElementChild || S.jeu.enCours) return;
  propositionsShaders[r.id] = e.pourquoi;
  const choix = await dialogue({
    titre: 'Préparer les shaders ?',
    html: `<p>${esc(e.pourquoi)}</p><p>Les préparer maintenant évite des saccades à ton prochain lancement.</p>`,
    boutons: [{ l: 'Plus tard', defaut: true }, { l: 'Préparer maintenant', cls: 'principal', v: 'ok' }],
  });
  if (choix) preparerShaders(r.id);
}

// Après l'installation ou la mise à jour d'un runner : le cache a peut-être changé.
sur('installation', d => {
  if (d && !d.enCours && d.etape === 'fini' && d.texte) setTimeout(() => verifierShaders(true), 2500);
});
document.addEventListener('DOMContentLoaded', () => setTimeout(() => verifierShaders(false), 8000));
