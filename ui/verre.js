/* Verre liquide : ce qui passe derrière l'élément est réfracté sur son bord, comme dans un verre épais.
 *
 * Principe (Chromium / WebView2) :
 *  - le bord est vu comme une lentille douce : plus on s'approche de l'arête, plus l'image derrière
 *    est tirée vers l'intérieur (carte de déplacement : canal R = x, G = y, 128 = rien) ;
 *  - la carte est donnée à UN filtre SVG (feImage + feDisplacementMap) utilisé dans `backdrop-filter`.
 *    Le centre reste net, le bord courbe l'image ;
 *  - un léger flou est appliqué AVANT la réfraction (CSS `blur()`, qui gère bien les bords) : le texte
 *    qui passe derrière devient une masse douce, jamais un dédoublement sale ;
 *  - aberration chromatique : quasi nulle (réglage `prisme`, 0 par défaut). Trois cartes décalées
 *    (une par couleur) étaient la cause des franges arc-en-ciel : elles ne sont plus utilisées sans demande.
 *
 * Pourquoi c'est propre : profil du bord continu (pas de pente infinie sur l'arête, pas de marche
 * à la sortie du rectangle), carte calculée à la résolution de l'écran, déplacement modéré
 * (quelques pixels, pas des dizaines) donc un échelon de l'image 8 bits vaut moins de 0,1 px.
 *
 * Les filtres sont gardés en cache par taille et réglages : rappeler `Verre.poser` après chaque
 * rendu ne coûte rien. Le liseré de lumière et l'ombre sont en CSS (classe `.verre`). */
const Verre = (() => {
  const NS = 'http://www.w3.org/2000/svg';
    let defs = null;
  let numero = 0;
  const filtres = new Map();          // clé -> id du filtre
  const suivis = new WeakMap();       // élément -> { o, obs }

  function racine() {
    if (defs && defs.isConnected) return defs;
    const svg = document.createElementNS(NS, 'svg');
    svg.setAttribute('aria-hidden', 'true');
    svg.setAttribute('width', '0');
    svg.setAttribute('height', '0');
    svg.style.cssText = 'position:absolute;width:0;height:0;pointer-events:none';
    defs = document.createElementNS(NS, 'defs');
    svg.appendChild(defs);
    document.body.appendChild(svg);
    return defs;
  }

  /* Profil du bord : déplacement (1 au bord extérieur, 0 au début de la partie plate), continu et lisse.
   * x = 0 à l'arête, 1 à la fin de la bande. Courbe en cloche douce, pente finie partout. */
  const PROFIL = x => {
    const u = 1 - Math.min(1, Math.max(0, x));
    return u * u * u * (u * (u * 6 - 15) + 10) * 0.35 + u * u * 0.65;   // smootherstep mêlé à une parabole
  };

  /* Carte de déplacement d'un rectangle aux coins arrondis, en PNG (data URL), à la résolution de l'écran. */
  function carte(w, h, r, bord, dpr) {
    const W = Math.max(1, Math.round(w * dpr));
    const H = Math.max(1, Math.round(h * dpr));
    const c = document.createElement('canvas');
    c.width = W;
    c.height = H;
    const ctx = c.getContext('2d');
    const img = ctx.createImageData(W, H);
    const d = img.data;
    const hw = w / 2;
    const hh = h / 2;
    r = Math.min(r, hw, hh);
    for (let Y = 0; Y < H; Y++) {
      const py = (Y + 0.5) / dpr - hh;
      for (let X = 0; X < W; X++) {
        const px = (X + 0.5) / dpr - hw;
        const qx = Math.abs(px) - (hw - r);
        const qy = Math.abs(py) - (hh - r);
        let dist, nx, ny;
        if (qx > 0 && qy > 0) {
          const len = Math.hypot(qx, qy) || 1;
          dist = r - len; nx = qx / len; ny = qy / len;
        } else if (qx > qy) {
          dist = r - qx; nx = 1; ny = 0;
        } else {
          dist = r - qy; nx = 0; ny = 1;
        }
        nx *= Math.sign(px) || 1;
        ny *= Math.sign(py) || 1;
        // dist < 0 (pixel d'angle hors de l'arrondi) : on garde la valeur de l'arête, sans marche.
        const m = dist < bord ? PROFIL(Math.max(0, dist) / bord) : 0;
        const i = (Y * W + X) * 4;
        d[i] = Math.round(127.5 - nx * m * 127);
        d[i + 1] = Math.round(127.5 - ny * m * 127);
        d[i + 2] = 128;
        d[i + 3] = 255;
      }
    }
    ctx.putImageData(img, 0, 0);
    return c.toDataURL('image/png');
  }

  function filtre(w, h, r, o, dpr) {
    const cle = [w, h, r, o.bord, o.force, o.prisme, dpr].join('|');
    const connu = filtres.get(cle);
    if (connu && document.getElementById(connu)) return connu;
    const id = `verre-${++numero}`;
    const f = document.createElementNS(NS, 'filter');
    f.setAttribute('id', id);
    f.setAttribute('x', '0');
    f.setAttribute('y', '0');
    f.setAttribute('width', String(w));
    f.setAttribute('height', String(h));
    f.setAttribute('filterUnits', 'userSpaceOnUse');
    f.setAttribute('color-interpolation-filters', 'sRGB');
    const s = o.force * 2;   // feDisplacementMap : décalage maximal = scale / 2
    const url = carte(w, h, r, Math.min(o.bord, w / 2, h / 2), dpr);
    if (o.prisme > 0) {
      const sR = s * (1 - o.prisme);
      const sB = s * (1 + o.prisme);
      f.innerHTML = `
        <feImage href="${url}" x="0" y="0" width="${w}" height="${h}" preserveAspectRatio="none" result="carte"/>
        <feDisplacementMap in="SourceGraphic" in2="carte" scale="${sR}" xChannelSelector="R" yChannelSelector="G" result="dr"/>
        <feDisplacementMap in="SourceGraphic" in2="carte" scale="${s}" xChannelSelector="R" yChannelSelector="G" result="dg"/>
        <feDisplacementMap in="SourceGraphic" in2="carte" scale="${sB}" xChannelSelector="R" yChannelSelector="G" result="db"/>
        <feColorMatrix in="dr" type="matrix" values="1 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 0 1 0" result="r"/>
        <feColorMatrix in="dg" type="matrix" values="0 0 0 0 0  0 1 0 0 0  0 0 0 0 0  0 0 0 1 0" result="g"/>
        <feColorMatrix in="db" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 1 0 0  0 0 0 1 0" result="b"/>
        <feBlend in="r" in2="g" mode="screen" result="rg"/>
        <feBlend in="rg" in2="b" mode="screen"/>`;
    } else {
      f.innerHTML = `
        <feImage href="${url}" x="0" y="0" width="${w}" height="${h}" preserveAspectRatio="none" result="carte"/>
        <feDisplacementMap in="SourceGraphic" in2="carte" scale="${s}" xChannelSelector="R" yChannelSelector="G"/>`;
    }
    racine().appendChild(f);
    filtres.set(cle, id);
    return id;
  }

  function appliquer(el) {
    const suivi = suivis.get(el);
    if (!suivi) return;
    if (!el.isConnected) {
      // Élément retiré par un nouveau rendu : on arrête de le suivre.
      suivi.obs.disconnect();
      suivis.delete(el);
      return;
    }
    const o = suivi.o;
    const w = Math.round(el.offsetWidth);
    const h = Math.round(el.offsetHeight);
    if (w < 4 || h < 4) return;
    const r = parseFloat(getComputedStyle(el).borderTopLeftRadius) || 0;
    const dpr = Math.min(2, Math.max(1, window.devicePixelRatio || 1));
    const id = filtre(w, h, r, o, dpr);
    el.style.setProperty('backdrop-filter', `${o.flou ? `blur(${o.flou}px) ` : ''}url(#${id}) saturate(${o.saturation}) brightness(${o.lumiere})`);
  }

  /* Pose le verre sur `el`. Réglages : bord (px), force (px), prisme (0 à 0,3),
   * flou (px), saturation, lumiere (luminosité du fond vu à travers). `force` = déplacement maximal à l'arête (px). */
  function poser(el, reglages = {}) {
    if (!el) return;
    const o = { bord: 18, force: 12, prisme: 0, flou: 0, saturation: 1.3, lumiere: 1, ...reglages };
    let suivi = suivis.get(el);
    if (!suivi) {
      // Premier affichage (avant que le filtre existe) : simple verre dépoli, jamais transparent.
      el.style.setProperty('backdrop-filter', `blur(${Math.max(6, o.flou)}px) saturate(${o.saturation})`);
      const obs = new ResizeObserver(() => appliquer(el));
      obs.observe(el);
      suivi = { o, obs };
      suivis.set(el, suivi);
    } else {
      suivi.o = o;
    }
    appliquer(el);
  }

  return { poser };
})();
