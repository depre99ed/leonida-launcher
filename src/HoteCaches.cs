using System.Text.Json.Nodes;

namespace Leonida;

// Commandes « caches.* » : taille des caches d'un runner et suppression (logique dans Caches.cs).
// Le calcul et la suppression tournent sur un fil à part : l'interface ne se bloque pas.
sealed partial class Hote
{
    readonly SemaphoreSlim suppressionCache = new(1, 1);   // une suppression à la fois

    async Task<object> ExecuterCaches(string m, JsonNode p)
    {
        var r = Runner(Json.S(p, "runner"));
        switch (m)
        {
            case "caches.mesurer":
                return await Task.Run(() => Caches.Mesurer(r));
            case "caches.supprimer":
            {
                var type = Json.S(p, "type");
                if (!await suppressionCache.WaitAsync(0)) throw new InvalidOperationException(Langue.T("Une suppression est déjà en cours.", "A deletion is already in progress."));
                try { return await Task.Run(() => Caches.Supprimer(this, r, type)); }
                finally { suppressionCache.Release(); }
            }
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }
}
