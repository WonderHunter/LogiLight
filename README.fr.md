<div align="center">

# LogiLight

**L'éclairage Logitech G, sans G HUB.**
Un seul `.exe` d'environ 170 Ko (plus des versions Linux et macOS) pour régler le RGB de ta souris et de ton
clavier Logitech G, enregistrer tes ambiances en préréglages et les changer depuis la zone de notification.

[English](README.md) · **Français**

![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)
![Linux et macOS](https://img.shields.io/badge/Linux%20%C2%B7%20macOS-b%C3%AAta-F5A623)
![.NET Framework 4](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4)
![Taille](https://img.shields.io/badge/taille-~170%20Ko-00A8FF)
![Licence : MIT](https://img.shields.io/badge/licence-MIT-3DDC84)

<img src="docs/hero-fr.png" alt="La fenêtre de LogiLight et son panneau rapide" width="880">

</div>

## Pourquoi

G HUB est une grosse suite qui tourne en permanence, pour quelque chose d'aussi simple que « mets ma
souris en violet ». LogiLight parle directement aux périphériques avec le protocole HID++ de Logitech :
pas de service, pas de compte, pas d'installation, pas de droits administrateur.

## Fonctionnalités

- **Réglage en direct.** Chaque appareil compatible a sa carte, avec un aperçu animé de ses zones. Les
  changements s'appliquent tout de suite et sont enregistrés automatiquement.
- **Effets.** Éteint, couleur fixe, respiration, cycle de couleurs, vague (avec direction) et couleur par
  zone, avec vitesse et luminosité, selon ce que l'appareil sait faire.
- **Tes préréglages.** Règle tes lumières, clique sur **Enregistrer mes lumières** et donne le nom de ton
  choix. Un clic le réapplique ; le clic droit permet de le remplacer, le renommer ou le supprimer.
- **Inspiration.** Des ambiances toutes prêtes (Arc-en-ciel, Respiration, Coucher de soleil, Aurore, Néon,
  Blanc) qui s'adaptent aux zones de chaque appareil.
- **Panneau rapide.** Un clic sur l'icône de la zone de notification ouvre un petit panneau : aperçus des
  appareils, tes préréglages, les ambiances et un interrupteur pour tout éteindre et tout rallumer.
- **Lancement avec Windows.** Applique ton éclairage à l'ouverture de session, le réapplique quand un
  appareil est rebranché ou quand le PC sort de veille, puis reste discrètement dans la zone de notification.
- **6 langues.** Français, English, Español, Deutsch, Italiano, Português, au choix dans le menu à drapeaux
  (par défaut, la langue de Windows).
- **Trouve tes appareils** grâce au catalogue de G HUB (lu en direct si G HUB est installé, sinon une copie
  intégrée), complété par une détection HID++ directe. Les appareils derrière un récepteur Lightspeed,
  Unifying ou Bolt sont aussi détectés.

## Téléchargement

Dans la [dernière version](../../releases/latest) :

| Système | Fichier | |
| --- | --- | --- |
| Windows 10 / 11 | `LogiLight.exe` | ~170 Ko, il suffit de le lancer |
| Linux (x64) | `LogiLight-linux-x64.tar.gz` | ~38 Mo, autonome |
| macOS, Apple Silicon | `LogiLight-macos-arm64.zip` | ~40 Mo |
| macOS, Intel | `LogiLight-macos-x64.zip` | ~42 Mo |

**Windows :** comme l'exe n'est pas signé, SmartScreen peut afficher « éditeur inconnu » : choisis
**Informations complémentaires → Exécuter quand même**, ou [compile-le toi-même](#compiler) en quelques
secondes.

**Alerte antivirus ?** Certains antivirus à détection par apprentissage automatique (Malwarebytes
indique par exemple `MachineLearning/Anomalous`) peuvent signaler `LogiLight.exe`. C'est un faux
positif : l'appli parle directement aux périphériques HID, peut se lancer avec Windows et se range dans
la zone de notification, comme le ferait un logiciel espion, et elle n'est pas signée, donc elle n'a
encore aucune réputation. Tout le code source est ici, et tu peux vérifier que ton fichier est bien
celui de la version : son SHA-256 est indiqué dans les [notes de version](../../releases/latest) et à
côté de chaque fichier sur la page de la version.

```powershell
Get-FileHash .\LogiLight.exe -Algorithm SHA256
```

**Linux et macOS** demandent une petite installation, voir plus bas. Ces versions sont nouvelles : elles
sont compilées et leur fenêtre est vérifiée automatiquement sur GitHub, mais elles **n'ont pas encore été
testées avec de vrais appareils**.

## Linux et macOS

Même fenêtre, mêmes préréglages et ambiances, construite avec [Avalonia](https://avaloniaui.net) sur
.NET 8 et partageant le code d'éclairage avec la version Windows. Le panneau rapide devient un menu dans
la zone de notification / la barre des menus : ouvrir la fenêtre, allumer/éteindre, préréglages, quitter.

<img src="docs/cross-fr.png" alt="LogiLight sous Linux et macOS" width="640">

### Linux

```sh
tar xzf LogiLight-linux-x64.tar.gz && cd LogiLight
# une seule fois : autoriser ton utilisateur à parler aux appareils Logitech
sudo cp 70-logilight.rules /etc/udev/rules.d/
sudo udevadm control --reload-rules && sudo udevadm trigger
./LogiLight
```

Sans la règle udev, les appareils ne peuvent pas être ouverts : la fenêtre affiche alors la commande à
copier. L'icône a besoin d'un hôte StatusNotifier (KDE, Cinnamon, XFCE… sous GNOME, l'extension
*AppIndicator*). **Lancer à l'ouverture de session** copie l'appli dans `~/.local/share/LogiLight/` et
ajoute `~/.config/autostart/logilight.desktop`. Réglages et préréglages : `~/.config/LogiLight/`.

### macOS

1. Décompresse et déplace **LogiLight.app** dans **Applications**.
2. L'appli n'est pas notarisée. La première fois, lance `xattr -cr /Applications/LogiLight.app` dans le
   Terminal (ou clic droit sur l'appli → **Ouvrir**).
3. Si aucun appareil n'apparaît, autorise LogiLight dans **Réglages Système › Confidentialité et sécurité ›
   Surveillance de l'entrée**, puis rouvre-la.

LogiLight vit dans la barre des menus, sans icône dans le Dock. **Lancer à l'ouverture de session** ajoute
un LaunchAgent (`~/Library/LaunchAgents/io.github.wonderhunter.logilight.plist`). Réglages et
préréglages : `~/.config/LogiLight/`. Sur les deux systèmes, `./LogiLight --probe` affiche le diagnostic
dans le terminal.

## Appareils pris en charge

LogiLight pilote tout appareil Logitech qui expose la fonction HID++ **`0x8070` Color LED Effects**.

| Appareil | État |
| --- | --- |
| G502 HERO / G502 HERO SE | Testé : bande DPI et logo, chacun avec son effet |
| G213 Prodigy | Testé : effets sur tout le clavier, ou 5 zones avec dégradé |
| Autres souris et claviers `0x8070` | Devrait marcher, non testé |
| Appareils sans fil derrière un récepteur | Détectés, non testés (pas de matériel) |
| Appareils avec d'autres fonctions d'éclairage (`0x8071`, RGB par touche…) | Affichés comme détectés, pas encore réglables |

Tu l'as essayé sur un autre appareil ? Les retours sont les bienvenus dans les issues, avec la sortie de
`LogiLight.exe --probe`.

## Utilisation

| | |
| --- | --- |
| **Fenêtre** | Lance `LogiLight.exe`. Fermer la fenêtre garde LogiLight dans la zone de notification. |
| **Panneau rapide** | Clic gauche sur l'icône. Clic droit pour *Ouvrir* / *Quitter*. |
| **Préréglages** | *Enregistrer mes lumières* mémorise l'éclairage de tous les appareils sous le nom de ton choix. |
| **Couleur unique** | Une seule couleur sur tous les appareils, en un clic. |
| **Langue** | Menu à drapeaux en haut de la fenêtre. |

### Lancer avec Windows

Quand l'option est activée, l'exe se copie dans `%LOCALAPPDATA%\Programs\LogiLight\` et cette copie est
lancée à l'ouverture de session avec `--tray` (utilisateur courant uniquement, sans droits administrateur).
Tu peux donc déplacer ou supprimer le fichier téléchargé. Désactiver l'option supprime la copie et
l'inscription au démarrage.

### Où sont tes données

Tout est dans `%APPDATA%\LogiLight\` : `settings.ini` (éclairage actuel), `presets.ini` (tes préréglages),
`ui.ini` (langue). Supprime le dossier pour repartir de zéro.

### G HUB et l'éclairage dynamique de Windows

Si G HUB tourne, il peut réécrire l'éclairage : la fenêtre affiche alors un bandeau avec un bouton
**Quitter G HUB**. Pour t'en passer définitivement, désactive son lancement automatique ou désinstalle-le.
Si l'**éclairage dynamique** de Windows (Paramètres › Personnalisation › Éclairage dynamique) est activé,
désactive-le aussi pour ces périphériques.

### Ligne de commande

| | |
| --- | --- |
| `LogiLight.exe` | Fenêtre + icône dans la zone de notification. Un second lancement réaffiche la fenêtre. |
| `LogiLight.exe --tray` | Applique l'éclairage enregistré et reste dans la zone de notification (ouverture de session). |
| `LogiLight.exe --apply` | Applique l'éclairage enregistré puis quitte. |
| `LogiLight.exe --probe` | Écrit un diagnostic des appareils détectés dans `%APPDATA%\LogiLight\probe.txt`. |

## Compiler

Aucun SDK ni IDE : le script utilise le compilateur C# fourni avec Windows (.NET Framework 4.x).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

L'exe est créé dans `dist\`. Pour mettre à jour le catalogue intégré depuis un G HUB installé :
`python tools/gen_catalog.py`.

Linux et macOS (il faut le SDK .NET 8) :

```sh
dotnet publish cross/LogiLight.csproj -c Release -r linux-x64     # ou osx-arm64, osx-x64
```

GitHub Actions compile, empaquette et fait des captures des deux à chaque push (`.github/workflows/cross.yml`).
L'exe Windows de chaque version est lui aussi compilé par GitHub Actions (`.github/workflows/windows.yml`).

## Comment ça marche

- **HID++ 2.0** sur les collections HID constructeur (`FF00`, `FF43`), via l'API HID de Windows en
  P/Invoke, avec des entrées/sorties asynchrones.
- Fonction **`0x8070`** : `getZoneInfo` / `getZoneEffectInfo` découvrent les zones et les effets de
  chacune ; `setZoneEffect` les applique (sans persistance : le profil embarqué n'est pas modifié).
- Les récepteurs sont interrogés via les registres HID++ 1.0 pour identifier les appareils appairés.
- Catalogue de G HUB : seuls ses fichiers JSON lisibles sont utilisés. Les fichiers chiffrés ne sont pas
  touchés.

```
src/
  App.cs        point d'entrée, instance unique, démarrage Windows, --tray / --apply / --probe
  Engine.cs     état partagé : appareils, réglages, préréglages, allumé/éteint, écritures groupées
  MainForm.cs   la fenêtre            Tray.cs     icône, panneau rapide, branchement et sortie de veille
  Lighting.cs   détection, encodage des effets, réglages
  Hid.cs        HID Windows + transport HID++
  Catalog.cs    catalogue d'appareils Json.cs     petit parseur JSON
  Presets.cs    ambiances intégrées, préréglages, simulation de l'aperçu
  Controls.cs   contrôles sombres dessinés à la main
  Lang.cs       traductions          LangFlags.cs  drapeaux dessinés
cross/          Linux et macOS (Avalonia, .NET 8), reprend les fichiers partagés de src/
  App.cs        point d'entrée, instance unique, ouverture de session    TrayMenu.cs  menu de l'icône
  MainWindow.cs la fenêtre            Ui.cs       thème, icônes, aperçu, palette
  Hid.cs        HID + transport HID++ via HidSharp (hidraw / IOKit)
```

## Politique de signature (Code signing policy)

Signature de code gratuite fournie par [SignPath.io](https://about.signpath.io), certificat de
[SignPath Foundation](https://signpath.org).

- Seul l'exe Windows d'une version est signé (`LogiLight.exe`). Il est compilé à partir de ce dépôt par
  GitHub Actions ([`windows.yml`](.github/workflows/windows.yml)), jamais sur une machine personnelle.
- Contributeurs et relecteurs : [WonderHunter](https://github.com/WonderHunter)
- Approbateurs : [WonderHunter](https://github.com/WonderHunter). Chaque demande de signature est
  approuvée à la main.
- La signature est en cours de mise en place : en attendant, les versions ne sont pas signées et leur
  SHA-256 est indiqué dans les notes de version.

**Confidentialité :** ce programme ne transmet aucune information à d'autres systèmes en réseau. Il
parle seulement à tes appareils Logitech, en USB ou via le récepteur sans fil, et garde ses réglages et
préréglages sur ton ordinateur.

## Avertissement

LogiLight est un projet indépendant, **ni affilié à Logitech, ni approuvé, ni soutenu par Logitech**.
Logitech, Logitech G, G HUB, LIGHTSYNC et les noms de produits sont des marques de Logitech. Utilisation à
tes risques : l'appli envoie les mêmes commandes d'éclairage que G HUB et n'écrit pas dans la mémoire
embarquée des appareils.

## Licence

[MIT](LICENSE)
