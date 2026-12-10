**Correctif**
• Fini les **erreurs 403** pendant les mises à jour : quand GitHub limite les demandes (60 par heure sans compte), le launcher télécharge directement le fichier de la release, toujours vérifié par SHA-256
• Les mises à jour du launcher et des runners (T2's Daddy, VODKA…) sont donc proposées même quand GitHub freine

**Fix**
• No more **403 errors** during updates: when GitHub rate-limits requests (60 per hour without an account), the launcher downloads the release file directly, still SHA-256 checked
• Launcher and runner updates (T2's Daddy, VODKA…) are offered even when GitHub throttles
