using System.Linq;
using System;
partial class Scout {
    static readonly string[][] translations=@"Invitation|Invite
Couleurs|Colors
Utilitaires|Utilities
Récents|Recent
Réglages|Settings
FRANÇAIS|FRENCH
ANGLAIS|ENGLISH
Français|French
Anglais|English
Dictionnaire|Dictionary
Adjectifs|Adjectives
Manuel|Manual
Aléatoire|Random
mixte|mixed
lettres|letters
Lettres et chiffres|Letters and digits
Lettres|Letters
mots et définitions|words and definitions
adjectifs|adjectives
dictionnaire|dictionary
TESTÉS|TESTED
Parcourir les mots manuellement|Browse words manually
Défilement automatique · historique local uniquement|Auto-scroll · local history only
Vérification Discord  ·  démarrage manuel|Discord check  ·  manual start
Analyse de l’historique local  ·  hors ligne|Local history analysis  ·  offline
Exploration locale  ·  hors ligne|Local browsing  ·  offline
Historique local · disponibilité actuelle inconnue|Local history · current availability unknown
Hors ligne  ·  Disponibilité Discord non vérifiée|Offline  ·  Discord availability not checked
libres à l’époque|previously available
occupés|taken
sans résultat|unknown
auparavant|previously
testé · résultat inconnu|tested · unknown result
non vérifié|not checked
Tous les mots de cette liste ont déjà été consultés.|All words in this list have been viewed.
Aucun résultat enregistré. F pour revoir tous les mots.|No saved results. Press F to show all words.
Orthographe :|Spelling:
Parcours terminé · Échap pour revenir|Finished · Esc to return
En pause · Espace Reprendre|Paused · Space to resume
Suivant|Next
Choisir|Select
Tous les mots|All words
Résultats connus|Known results
Retour au début.|Back to start.
Historique enregistré dans journal.tsv|History saved to journal.tsv
Historique|History
Consultations locales|Local history
Aucune entrée enregistrée.|No entries yet.
Recherche en pause|Search paused
Ligne|Row
Début|Home
Fin|End
Retour|Back
Échap|Esc
Quitter|Quit
Relancer|Restart
Démarrer|Start
Espace pour démarrer ou reprendre.|Space to start or resume.
Espace pour démarrer|Space to start
Espace pour reprendre.|Space to resume.
Espace pour continuer.|Space to continue.
Espace|Space
En pause|Paused
Testés :|Checked:
Limites HTTP 429 cette session :|HTTP 429s this session:
Quota API :|API quota:
non communiqué|not provided
restantes (dernière réponse)|remaining (last response)
restante (HTTP 429)|remaining (HTTP 429)
à confirmer au prochain essai|pending next attempt
renouvellement vers|resets around
Trop de requêtes. Reprise à|Too many requests. Resuming at
Nouvel essai dans|Retry in
nouvel essai dans|retry in
recherche arrêtée|search stopped
Enregistré dans|Saved to
En attente de Discord|Waiting for Discord
Fermeture après la réponse|Closing after response
Prochain essai possible à|Next attempt at
Prochain essai|Next attempt
Recherche en cours|Searching
Tous les pseudos ont été vérifiés.|All usernames checked.
Délai de réponse dépassé|Request timed out
[LIBRE|[AVAILABLE
[OCCUPÉ|[TAKEN
[TESTÉ]|[CHECKED]
[LIMITE]|[LIMIT]
[ATTENTE]|[WAIT]
[ERREUR]|[ERROR]
[RÉSEAU]|[NETWORK]
[FIN]|[END]
Fuseau du PC :|PC time zone:
JJ/MM/AAAA|DD/MM/YYYY
Entrée Convertir|Enter Convert
Suppr Effacer|Del Clear
Copier|Copy
Copié :|Copied:
Presse-papiers occupé. Réessaie.|Clipboard busy. Try again.
Date invalide. Exemple :|Invalid date. Example:
Heure inexistante ou ambiguë au changement d’heure.|Invalid or ambiguous time at daylight saving change.".Replace("\r","").Split('\n').Select(line=>line.Split('|')).ToArray();
    string Ui(string s){
        if(controls==1)s=s.Replace("[Q] Quitter","[X] Quitter").Replace("Q Quitter","X Quitter");
        if(controls!=0)s=s.Replace("↑ ↓",controls==1?"Z/S":"W/S").Replace("← →",controls==1?"Q/D":"A/D").Replace("→ Suivant","D Suivant");
        if(english)foreach(var pair in translations)s=s.Replace(pair[0],pair[1]);
        return s;
    }
}


