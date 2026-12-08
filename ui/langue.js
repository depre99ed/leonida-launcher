'use strict';
/* Langue de l'interface. Le code écrit l'interface en français ; en anglais, chaque texte affiché
   (nœuds de texte, title, placeholder, aria-label) est remplacé après coup grâce au dictionnaire
   de en.js : correspondance exacte d'abord, puis motifs (textes avec des nombres ou des noms).
   Un texte inconnu reste en français. Les noms venant des données (runners, configs) ne sont
   jamais dans le dictionnaire, donc jamais traduits. */
const Langue = (() => {
  let code = 'fr';
  const attributs = ['title', 'placeholder', 'aria-label'];
  const norm = s => s.replace(/\s+/g, ' ').trim();

  function traduireTexte(s) {
    if (code === 'fr' || !s || !window.TRAD_EN) return s;
    const t = norm(s);
    if (!t || !/[a-zà-ÿ]/i.test(t)) return s;
    let r = window.TRAD_EN.dico[t];
    if (r == null)
      for (const [rx, rep] of window.TRAD_EN.motifs) {
        if (rx.test(t)) { r = t.replace(rx, rep); break; }
      }
    if (r == null || r === t) return s;
    // Garde les espaces autour du texte d'origine (mise en page en ligne).
    const avant = s.match(/^\s*/)[0], apres = s.match(/\s*$/)[0];
    return avant + r + apres;
  }

  function traduire(racine) {
    if (code === 'fr' || !racine) return;
    if (racine.nodeType === 3) {
      const v = traduireTexte(racine.nodeValue);
      if (v !== racine.nodeValue) racine.nodeValue = v;
      return;
    }
    if (racine.nodeType !== 1 && racine.nodeType !== 9 && racine.nodeType !== 11) return;
    const w = document.createTreeWalker(racine, NodeFilter.SHOW_TEXT, {
      acceptNode: n => n.parentElement && /^(SCRIPT|STYLE)$/.test(n.parentElement.tagName) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT,
    });
    for (let n; (n = w.nextNode());) {
      const v = traduireTexte(n.nodeValue);
      if (v !== n.nodeValue) n.nodeValue = v;
    }
    const els = racine.querySelectorAll ? racine.querySelectorAll('[title],[placeholder],[aria-label]') : [];
    for (const el of [racine, ...els]) {
      if (!el.getAttribute) continue;
      for (const a of attributs) {
        const v = el.getAttribute(a);
        if (v) { const t = traduireTexte(v); if (t !== v) el.setAttribute(a, t); }
      }
    }
  }

  // Tout ce qui s'ajoute à la page (vues, dialogues, menus, toasts) est traduit au passage.
  const obs = new MutationObserver(liste => {
    if (code === 'fr') return;
    for (const m of liste) {
      if (m.type === 'characterData') traduire(m.target);
      else if (m.type === 'attributes') traduire(m.target);
      else m.addedNodes.forEach(traduire);
    }
  });

  function definir(c) {
    code = c === 'en' ? 'en' : 'fr';
    document.documentElement.lang = code;
    if (code === 'en') traduire(document.body);
  }

  function demarrer() {
    obs.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: attributs });
  }

  return { definir, demarrer, traduire, t: traduireTexte, get code() { return code; } };
})();
// Avant la réponse du launcher : le dernier choix, sinon la langue de Windows.
Langue.definir(localStorage.getItem('langue') || (/^fr/i.test(navigator.language || '') ? 'fr' : 'en'));
document.addEventListener('DOMContentLoaded', () => { Langue.demarrer(); Langue.traduire(document.body); });
