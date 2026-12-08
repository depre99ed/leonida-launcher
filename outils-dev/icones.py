# Icônes originales pour la version publique « Leonida Launcher » : le VI / 6 de GTA VI bien
# visible, dessiné avec une police de Windows (Segoe UI Black), sans reprendre le logo officiel
# (pas de lettres en dégradé, pas de typographie Rockstar).
# Écrit marque\propositions\<nom>.png (512 px), .ico (16 à 256 px) et apercu.png.
import os
from PIL import Image, ImageDraw, ImageFont

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.join(ICI, "..", "marque", "propositions")
os.makedirs(SORTIE, exist_ok=True)
T = 1024
ROSE, ORANGE, NUIT, BLANC = (255, 61, 139), (255, 138, 61), (18, 18, 22), (255, 255, 255)
NOIRE = r"C:\Windows\Fonts\seguibl.ttf"


def fond(couleur):
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0))
    ImageDraw.Draw(im).rounded_rectangle((40, 40, T - 40, T - 40), radius=220, fill=couleur)
    return im


def texte_centre(d, texte, taille, cx, cy, couleur):
    f = ImageFont.truetype(NOIRE, taille)
    x0, y0, x1, y1 = d.textbbox((0, 0), texte, font=f)
    d.text((cx - (x0 + x1) / 2, cy - (y0 + y1) / 2), texte, font=f, fill=couleur)


def disque_couchant(im, cx, cy, r, bandes=True):
    disque = Image.new("RGBA", (T, T), (0, 0, 0, 0))
    d = ImageDraw.Draw(disque)
    for y in range(cy - r, cy + r):
        k = (y - (cy - r)) / (2 * r)
        c = tuple(int(ROSE[i] + (ORANGE[i] - ROSE[i]) * k) for i in range(3))
        dx = int(max(0, r * r - (y - cy) ** 2) ** 0.5)
        d.line((cx - dx, y, cx + dx, y), fill=c + (255,))
    if bandes:
        for i, h in enumerate((18, 26, 34, 42)):
            y0 = cy + int(r * 0.30) + i * int(r * 0.17)
            d.rectangle((0, y0, T, y0 + h), fill=(0, 0, 0, 0))
    im.alpha_composite(disque)


def soleil_vi():
    # « VI » blanc posé sur un soleil couchant rayé.
    im = fond(NUIT)
    disque_couchant(im, 512, 540, 330)
    texte_centre(ImageDraw.Draw(im), "VI", 400, 512, 430, BLANC)
    return im


def six():
    # Un grand « 6 » blanc sur rose, ligne d'horizon dessous.
    im = fond(ROSE)
    d = ImageDraw.Draw(im)
    texte_centre(d, "6", 700, 512, 470, BLANC)
    d.rounded_rectangle((250, 826, 774, 850), radius=12, fill=(255, 197, 220, 255))
    return im


def vi_horizon():
    # « VI » blanc sur nuit, petit soleil au-dessus de l'horizon rose.
    im = fond(NUIT)
    disque_couchant(im, 512, 250, 110, bandes=False)
    d = ImageDraw.Draw(im)
    texte_centre(d, "VI", 470, 512, 560, BLANC)
    d.rounded_rectangle((200, 808, 824, 836), radius=14, fill=ROSE)
    return im


def sauver(nom, im):
    png = im.resize((512, 512), Image.LANCZOS)
    png.save(os.path.join(SORTIE, nom + ".png"))
    im.resize((256, 256), Image.LANCZOS).save(os.path.join(SORTIE, nom + ".ico"),
                                             sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    return png


# Les anciennes propositions (sans le 6) sont rangées à part.
ancien = os.path.join(SORTIE, "sans-6")
os.makedirs(ancien, exist_ok=True)
for f in os.listdir(SORTIE):
    if f.split(".")[0] in ("soleil", "lecture", "palme"):
        os.replace(os.path.join(SORTIE, f), os.path.join(ancien, f))

icones = [("soleil-vi", soleil_vi()), ("six", six()), ("vi-horizon", vi_horizon())]
apercu = Image.new("RGB", (3 * 300 + 4 * 40, 420), (11, 11, 12))
d = ImageDraw.Draw(apercu)
police = ImageFont.truetype("segoeui.ttf", 22)
for i, (nom, im) in enumerate(icones):
    png = sauver(nom, im)
    x = 40 + i * 340
    grand = png.resize((300, 300), Image.LANCZOS)
    apercu.paste(grand, (x, 40), grand)
    for j, s in enumerate((16, 24, 32)):
        p = png.resize((s, s), Image.LANCZOS)
        apercu.paste(p, (x + j * 42, 360 + (32 - s) // 2), p)
    d.text((x + 136, 362), f"{i + 1}. {nom}", fill=(200, 200, 205), font=police)
apercu.save(os.path.join(SORTIE, "apercu.png"))
print("ok", SORTIE)
