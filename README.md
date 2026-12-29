# Project-ZONE

Project-ZONE je pripravovaná multiplayerová survival horror FPS pre PC.
Hráči sa vydávajú na PvPvE expedície do fiktívnych postapokalyptických
lokalít inšpirovaných Slovenskom.

## Stav vývoja

V `game/` je vývojový základ Unity s klientskou Lobby, spoločnou skúšobnou
scénou a samostatným serverovým štartom. [Backend](backend/README.md) obsahuje
základ Quarkusu s PostgreSQL, migráciami a testami v JUnit Jupiter 6.
Vo vývojovom klientovi sa dá lokálne vyskúšať [pohyb a FPS kamera](docs/engineering/NET-002.md).
Integrácia siete, hlasu a Steamu do hry zostáva otvorená.

Podľa [ADR-0002](docs/adr/ADR-0002-photon-fusion-and-voice.md) sme zvolili
**Photon Fusion 2** v režime `GameMode.Server` a **Photon Voice 2** s Opus.
Vlastný Linux server riadi expedíciu. Photon Cloud zabezpečuje sieťové služby.
[Izolované skúšky NET-000](docs/engineering/NET-000.md) odhalili chyby pri importe
v Unity 6.7. S dočasnou úpravou SDK sa v izolovanej kópii podarilo
[pripojiť klientov Linux a Windows k spoločnému serveru](docs/engineering/NET-001.md)
a [overiť pohyb dvoch hráčov](docs/engineering/NET-003.md).
Novšia predikcia zrážok R2 zatiaľ prešla skúškou na Fedore.

## Plánovaná architektúra

| Adresár | Účel |
| --- | --- |
| `game/` | Unity 6.7 LTS, URP, C#, Photon Fusion 2 a Photon Voice 2 pre klienta a autoritatívny dedikovaný Linux server |
| `backend/` | Quarkus 3.40 LTS, Java 25 LTS a PostgreSQL v modulárnom monolite |
| `contracts/catalog/` | Spoločný verzovaný JSON katalóg predmetov |
| `contracts/api/` | Schémy API a zdieľané kontrakty |
| `infrastructure/` | Rootless Podman a Podman Compose lokálne, kompatibilita s Dockerom a OCI |
| `docs/` | Herný dizajn, technické rozhodnutia a míľniky |

Prázdne adresáre obsahujú dočasné súbory `.gitkeep`. Odstránime ich
pri pridaní prvého obsahu príslušného adresára.

## Dokumentácia

- [Game Design Document](docs/GDD.md)
- [Technical Design Document](docs/TDD.md)
- [Development Roadmap](docs/ROADMAP.md)
- [Agent Working Agreements](AGENTS.md)
- [BOOT-006 — Testy Unity a backendu, Docker a GitHub Actions](docs/engineering/BOOT-006.md)

## Vývojové prostredie a overenie

Vývoj počíta s Fedorou a testovaním klienta aj na Windows.
V koreňovom adresári možno overiť Git, Git LFS a priradenie atribútov.

```sh
git --version
git lfs version
git check-attr filter text -- game/Assets/Example.png game/Assets/Example.png.meta
git diff --check
```

Vybrané binárne formáty v `game/Assets/` vrátane PNG, JPEG, OGG a MP3
používajú Git LFS. Presný zoznam je v [.gitattributes](.gitattributes).
Unity scény, prefaby a súbory `.meta` patria do bežného Gitu.
Pri presune assetu zachovaj aj jeho `.meta` a GUID.

## Spustenie Unity

V Unity Hub otvor adresár `game/` pomocou 6000.7.1f1 (d6f3d73be958).
Použi balíčky z `Packages/manifest.json` a `Packages/packages-lock.json`.
URP 17.7.0 používa Forward. Low je východiskom na Linuxe, Windows profil
vyberá Medium. V Build Profiles aktivuj klientsky profil a po dokončení
kompilácie otvor `Assets/_Game/Scenes/ClientBootstrap.unity`. Play Mode
načíta Lobby. Tlačidlo Open Test Scene otvorí lokálny greybox.
Pohyb ovládaš cez WASD, pohľad myšou. Caps Lock prepína chôdzu a beh,
držaním Shift šprintuješ. C prepína prikrčenie a Z ľah. Držaním Q alebo E
sa vykloníš doľava alebo doprava. Esc uvoľní kurzor, ľavý klik obnoví ovládanie.

Serverový profil vyžaduje modul Linux Dedicated Server. Po prepnutí počkaj
na obnovenie domény a otvor `ServerBootstrap.unity`. Scény druhého targetu
neukladaj s chýbajúcimi komponentmi. Klient načítava ClientBootstrap, Lobby
a Expedition_City. Server načítava ServerBootstrap a Expedition_City.
Mapa má index 2 na klientovi a 1 na serveri. Pri integrácii Fusion používaj
rovnakú cestu scény na oboch stranách a over jej sieťovú identifikáciu.

## Lokálne testy a buildy na Fedore

Zavri Editor pre tento projekt. V koreňovom adresári repozitára nastav
premenné v Bash. Príkazy vykonávaj postupne. Grafické testy vyžadujú
desktopovú reláciu a prístup ku GPU.

```bash
E="$HOME/Unity/Hub/Editor/6000.7.1f1/Editor"
O="$PWD/artifacts/BOOT-004"
mkdir -p "$O"/{Logs,Builds,TestResults}
(
set -e
results=$(mktemp -d "$O/TestResults/run.XXXXXXXX")
echo "$results"
for mode in EditMode PlayMode; do
  "$E/Unity" -batchmode -force-vulkan -projectPath "$PWD/game" \
    -activeBuildProfile Assets/Settings/BuildProfiles/LinuxClientDevelopment.asset \
    -runTests -testPlatform "$mode" -testResults "$results/$mode.xml" \
    -logFile "$results/$mode.log"
  python3 - "$results/$mode.xml" <<'PY'
import sys
import xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(sys.argv[1], r.get("result"), r.get("passed"), "/", r.get("total"))
if r.get("result") != "Passed" or not int(r.get("passed")) == int(r.get("total")) > 0:
    sys.exit("Incomplete Unity test run")
PY
done
)
```

Pokračuj iba po úspechu oboch režimov. Každý beh má vlastné XML a logy.
Buildy používajú rovnaké verzované profily ako ručný Build v Editore.

```bash
for n in LinuxClient LinuxServer WindowsClient; do
  "$E/Unity" -batchmode -nographics -quit -projectPath "$PWD/game" \
    -activeBuildProfile "Assets/Settings/BuildProfiles/${n}Development.asset" \
    -executeMethod "Game.Editor.DevelopmentBuild.Build$n" \
    -logFile "$O/Logs/$n.log" || break
done
```

V logoch skontroluj `ZONE result=Succeeded` a návratové kódy. Hranice
Game.Contracts a Game.Networking zatiaľ nemajú skripty,
preto Unity nemusí generovať ich DLL. Pri tomto patchi sme pozorovali
chýbajúce fingerprinty vstavaných modulov a chybu UPM EPIPE pri ukončovaní.
Nové chyby importu, podpisov alebo kompilácie vyhodnoť samostatne.

```bash
"$O/Builds/LinuxClient/Zone.x86_64" -zoneSmoke -screen-fullscreen 0 \
  -screen-width 1280 -screen-height 720 -logFile "$O/Logs/LinuxClient-run.log"
"$O/Builds/LinuxServer/Zone.x86_64" -zoneSmoke -batchmode -nographics \
  -logFile "$O/Logs/LinuxServer-run.log"
```

Sonda vo vývojovom builde sa ukončí po kontrole scény. Očakáva sa
`ZONE smoke=True` a návratový kód 0. Windows import a spustenie
`WindowsClient/Zone.exe` cez Direct3D 11 vyžadujú samostatnú kontrolu
na Windows. Pred zdieľaním logov odstráň súkromné údaje.

## Bezpečnosť a spolupráca

Tajomstvá uchovávaj mimo repozitára. Do verzovaných šablón prostredia
patria iba zástupné hodnoty. Pred stagingom skontroluj konkrétne cesty
a obsah zmien. Pravidlá [.gitignore](.gitignore) nekontrolujú obsah súborov.

Používame GitHub Flow so samostatnou vetvou pre každú úlohu a kontrolou
zmien pred zlúčením. Podľa [AI-003](AGENTS.md#ai-003-task-permissions)
môže koordinátor pri zadanej implementácii vytvoriť vetvu, vykonať kontroly,
pripraviť commit, odoslať vetvu do repozitára projektu a otvoriť PR bez ďalších
potvrdení. Každé zlúčenie schvaľuje vlastník po kontrole PR.

[Backend CI](.github/workflows/backend-ci.yml) overuje zmeny
backendu, kontraktov, Compose a samotného workflow pri PR aj pri odoslaní
do `main`. Unity testujeme lokálne. Overenie licencie a podpory GameCI
zostáva samostatnou úlohou.
