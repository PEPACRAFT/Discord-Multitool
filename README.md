# 04/05/2010 · Discord Multitool

Application Windows x64 pour piloter un bot Discord depuis un terminal et une interface web locale.

## Installation

[Télécharger la version Windows 2.13.0](https://github.com/PEPACRAFT/Discord-Multitool/releases/download/v2.13.0/Setup-04052010-2.13.0.exe)

1. Lance l’installateur. Il inclut Python et les dépendances.
2. Ouvre **Connexions** et ajoute ton propre bot officiel.
3. Choisis **Bot** pour les commandes rapides ou **Interface** pour ouvrir le tableau de bord. Garde la console ouverte.

L’installateur est non signé. Son empreinte SHA-256 est indiquée dans la publication.

## Fonctionnalités

- Gestion des salons, rôles, invitations et messages selon les permissions du bot.
- Éditeur d’embeds avec aperçu, émojis du serveur, champs, boutons et import JSON.
- Outils de mise en forme, horodatages, couleurs, identifiants et analyse locale des exports Discord.
- Annonces privées réservées aux membres qui ont explicitement choisi de les recevoir.

## Confidentialité

Utilise uniquement un jeton de bot officiel. Ne publie jamais ton jeton, une URL de webhook ou ton lien de session. Les profils enregistrés sont protégés par Windows DPAPI. Le guide précise les données conservées localement.

[Guide du bot](Configuration/Guide-bot.txt) · [Crédits et licences des ressources](Licences/)

## Compilation locale

Sous Windows x64 avec .NET Framework 4.8 et Python 3.15 x64, exécute ces commandes dans PowerShell à la racine du dépôt.

```powershell
py -3.15 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r Sources\requirements.txt
.\Sources\build.cmd
.\Pseudo.exe
```

Pour reconstruire l’installateur, exécute ensuite `.\.venv\Scripts\python.exe Installation\build.py`. Les tests de navigateur nécessitent Edge et Playwright.
