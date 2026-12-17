# Project-ZONE

Project-ZONE je pripravovaná multiplayerová survival horror FPS pre PC.
Hráči sa vydávajú na PvPvE expedície do fiktívnych postapokalyptických
lokalít inšpirovaných Slovenskom.

## Stav vývoja

Repozitár obsahuje dokumentáciu a základnú konfiguráciu vývoja.
Unity projekt, backend, automatizované testy a CI zatiaľ nie sú súčasťou checkoutu.

## Plánovaná architektúra

| Adresár | Účel |
| --- | --- |
| `game/` | Unity 6.7 LTS, URP, C# a FishNet Free pre klienta a autoritatívny dedikovaný Linux server |
| `backend/` | Quarkus 3.40 LTS, Java 25 LTS a PostgreSQL v modulárnom monolite |
| `contracts/catalog/` | Spoločný verzovaný JSON katalóg predmetov |
| `contracts/api/` | Schémy API a zdieľané kontrakty |
| `infrastructure/` | Docker Compose pre lokálny vývoj a infraštruktúrne konfigurácie |
| `docs/` | Herný dizajn, technické rozhodnutia a míľniky |

Prázdne adresáre obsahujú dočasné súbory `.gitkeep`. Pred inicializáciou
Unity a Quarkusu ich odstránime v príslušných úlohách.

## Dokumentácia

- [Game Design Document](docs/GDD.md)
- [Technical Design Document](docs/TDD.md)
- [Development Roadmap](docs/ROADMAP.md)
- [Agent Working Agreements](AGENTS.md)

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

## Bezpečnosť a spolupráca

Tajomstvá uchovávaj mimo repozitára. Do verzovaných šablón prostredia
patria iba zástupné hodnoty. Pred stagingom skontroluj konkrétne cesty
a obsah zmien. Pravidlá [.gitignore](.gitignore) nekontrolujú obsah súborov.

Používame GitHub Flow so samostatnou vetvou pre každú úlohu a kontrolou
zmien pred zlúčením. Commit, push a merge vyžadujú samostatné schválenie
vlastníka. GitHub Actions a GameCI sú plánované v ďalších míľnikoch.
