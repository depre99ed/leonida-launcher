/* Verre liquide « prisme » : ce qui passe derrière l'élément est réellement réfracté.
 *
 * Principe (Chromium / WebView2) :
 *  - le bord de l'élément est vu comme une lentille épaisse (profil « squircle » convexe) ;
 *  - pour chaque pixel du bord, on calcule avec la loi de Snell (indice 1,5) de combien le rayon
 *    est dévié vers l'intérieur : c'est la carte de déplacement (canal R = x, G = y, 128 = rien) ;
 *  - la carte est donnée à un filtre SVG (feImage + feDisplacementMap) utilisé dans
 *    `backdrop-filter` ; le centre reste net, les bords courbent et grossissent l'image ;
 *  - prisme : rouge, vert et bleu sont déviés de façon un peu différente (le bleu plus que le
 *    rouge, comme dans un vrai verre), ce qui donne les franges colorées sur les bords.
 *
 * Les filtres sont gardés en cache par taille et réglages : rappeler `Verre.poser` après chaque
 * rendu ne coûte rien. La carte est calculée à la résolution de l'écran (devicePixelRatio).
 * Le liseré de lumière et l'ombre sont en CSS (classe `.verre`). */
const Verre = (() => {
  const NS = 'http://www.w3.org/2000/svg';
  const INDICE = 1.5;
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

  /* Profil du bord : déplacement (0 à 1) selon la position dans la bande du bord
   * (x = 0 au bord extérieur, 1 au début de la partie plate). */
  const PROFIL = (() => {
    const n = 256;
    const hauteur = x => Math.pow(1 - Math.pow(1 - x, 4), 0.25);
    const brut = new Float32Array(n);
    let max = 0;
    for (let i = 0; i < n; i++) {
      const x = (i + 0.5) / n;
      const e = 1e-3;
      const pente = (hauteur(Math.min(1, x + e)) - hauteur(Math.max(0, x - e))) / (2 * e);
      const theta = Math.atan(pente);                         // inclinaison de la surface
      const thetaT = Math.asin(Math.sin(theta) / INDICE);     // rayon dans le verre (Snell)
      const v = Math.tan(theta - thetaT) * hauteur(x);        // décalage x épaisseur
      brut[i] = v;
      if (v > max) max = v;
    }
    for (let i = 0; i < n; i++) brut[i] /= max || 1;
    return x => brut[Math.min(n - 1, Math.max(0, Math.floor(x * n)))];
  })();

  /* Carte de déplacement d'un rectangle aux coins arrondis, en PNG (data URL). */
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
        let vx = 0, vy = 0;
        if (dist >= 0 && dist < bord) {
          const m = PROFIL(dist / bord);
          vx = -nx * m;
          vy = -ny * m;
        }
        const i = (Y * W + X) * 4;
        d[i] = 128 + vx * 127;
        d[i + 1] = 128 + vy * 127;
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
    const s = o.force;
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
    el.style.setProperty('backdrop-filter', `url(#${id})${o.flou ? ` blur(${o.flou}px)` : ''} saturate(${o.saturation}) brightness(${o.lumiere})`);
  }

  /* Pose le verre sur `el`. Réglages : bord (px), force (px), prisme (0 à 0,3),
   * flou (px), saturation, lumiere (luminosité du fond vu à travers). */
  function poser(el, reglages = {}) {
    if (!el) return;
    const o = { bord: 16, force: 30, prisme: 0.14, flou: 0, saturation: 1.5, lumiere: 1, ...reglages };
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
