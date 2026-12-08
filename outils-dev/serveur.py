# Serveur de maquette du launcher : sert launcher/ui, et /media/fond.png lu
# directement dans le dossier du jeu (aucune copie). Usage : python serveur.py 8765
import http.server
import os
import sys

RACINE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ui")
# Dossier du jeu pour l'image de fond (variable LAUNCHER_JEU) ; sans lui, pas de fond.
JEU = os.environ.get("LAUNCHER_JEU", "")
MEDIAS = {"/media/fond.png": "xbs_splash.png", "/media/logo.png": "xbs_logo_480.png"}


class Gestion(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=os.path.abspath(RACINE), **k)

    def do_GET(self):
        chemin = self.path.split("?")[0]
        if chemin.startswith("/media/tests/"):
            # Images des tests de la maquette (ui/dev/export/media/tests/...).
            self.path = "/dev/export" + chemin
            return super().do_GET()
        if chemin in MEDIAS:
            fichier = os.path.join(JEU, MEDIAS[chemin])
            try:
                with open(fichier, "rb") as f:
                    data = f.read()
            except OSError:
                self.send_error(404)
                return
            self.send_response(200)
            self.send_header("Content-Type", "image/png")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        if chemin in ("/", "/index.html"):
            # La vraie page, avec la maquette branchée juste avant app.js.
            with open(os.path.join(RACINE, "index.html"), encoding="utf-8") as f:
                html = f.read().replace('<script src="app.js"></script>',
                                        '<script src="/dev/maquette-sauvegardes.js"></script><script src="/dev/maquette.js"></script><script src="/app.js"></script>')
            data = html.replace('href="app.css"', 'href="/app.css"').encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        return super().do_GET()

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, *a):
        pass


if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8765
    http.server.ThreadingHTTPServer(("127.0.0.1", port), Gestion).serve_forever()
