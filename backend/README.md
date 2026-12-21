# Project-ZONE backend

Jeden modulárny monolit používa Java 25, Quarkus 3.40.2.1 a PostgreSQL 18.7.
BOOT-005 poskytuje technické HTTP kontroly a migráciu schémy. Herné API
a autentifikácia sú ďalšie úlohy. Pozri [ADR-0001](../docs/adr/ADR-0001-rootless-podman-local-development.md).

## Požiadavky

Na Fedore používame JDK 25 vrátane javac, Bash, Python 3, curl, unzip,
Rootless Podman 5.8.9, podman-compose 1.6.0 a aktívny používateľský
podman.socket. Maven Wrapper 3.3.4 stiahne Maven 3.9.16 a overí SHA-256.
Na prvé spustenie treba prístup k Maven Central a Docker Hub.

Príkazy pre infraštruktúru spúšťaj z koreňa repozitára. Porty 15432 a 8080
musia byť voľné. Všetky služby pre lokálny vývoj počúvajú na loopbacku.

## Lokálna databáza

Prvýkrát vytvor ignorovaný súbor s náhodným heslom. Príkaz skončí chybou,
ak súbor už existuje. Heslo si ponechaj po celý čas používania zväzku.

```bash
(
  umask 077
  python3 - <<'PY'
from pathlib import Path
import secrets
with Path('infrastructure/compose/.env').open('x') as out:
    print('ZONE_DB_PASSWORD=' + secrets.token_hex(32), file=out)
PY
)
```

Alternatívou je vyplniť lokálnu kópiu `.env.example` rovnako dlhým
hexadecimálnym heslom. Nekopíruj do nej produkčné údaje.

```bash
compose=(podman-compose -p zone-dev --env-file infrastructure/compose/.env -f infrastructure/compose/compose.yaml)
"${compose[@]}" config -q
"${compose[@]}" up -d --wait --wait-timeout 90 postgres
"${compose[@]}" ps
```

Vývojová databáza `zone_dev` používa `127.0.0.1:15432` a trvalý zväzok
na `/var/lib/postgresql`. Používateľ vytvorený image má administrátorské
práva iba v tejto vývojovej inštancii. Zmena hesla v súbore neaktualizuje
existujúci zväzok.

## Quarkus dev

Z koreňa spusti v Bash nasledujúci blok. Premenné zostanú v podprocese.
Pri vlastnom .env použi len dôveryhodný súbor s jedným riadkom podľa šablóny.

```bash
(
  set -e
  export JAVA_HOME=/usr/lib/jvm/java-25-openjdk
  export ZONE_DB_PASSWORD="$(sed -n 's/^ZONE_DB_PASSWORD=//p' infrastructure/compose/.env)"
  test -n "$ZONE_DB_PASSWORD"
  cd backend
  ./mvnw quarkus:dev -Ddebug=false
)
```

Flyway vytvorí schému `zone` pri prvom štarte. Nasadenú V1 neupravuj.
Pridaj nasledujúcu verziovanú migráciu. V druhom termináli over stav.

```bash
for path in health health/live health/ready health/started; do
  curl -fsS --max-time 10 "http://127.0.0.1:8080/q/$path"
done
```

Očakávaný stav je HTTP 200 a UP. Po výpadku databázy má readiness vrátiť
503 DOWN a liveness zostať UP.

## Testy a JVM balík

Pred čistým buildom ukonči dev režim cez Ctrl+C. Testy nepotrebujú dev DB.
Z koreňa na lokálnom Podmane spusti:

```bash
backend/scripts/verify-podman.sh
```

Skript odmietne CI, root a dostupné systémové aj používateľské Docker
sockety. Vyžaduje `XDG_RUNTIME_DIR=/run/user/$UID` a používateľský
`podman/podman.sock` s právami 0600 alebo 0660. Overí rootless API aj
socket vybraný Testcontainers. Izoluje domov JVM a používa lokálnu Maven
cache. Maven spúšťa z prázdneho dočasného adresára s cestou k POM cez
`-f`, aby Quarkus neuložil lokálne nastavenia z pracovného adresára
do vygenerovaných tried. Nastavenia DOCKER_HOST a vypnutie Ryuku platia
len pre tento beh.

Launcher drží výhradný zámok adresára `backend/` až do ukončenia kontroly
a upratovania. Druhý launcher v tom istom checkoute skončí pred spustením
Mavenu. Pri ukončení procesu systém zámok uvoľní. Priamy Maven tento zámok
nepoužíva. Súbežné spustenie priamych buildov medzi sebou alebo s launcherom
v rovnakom checkoute je nepodporované, pretože zdieľajú `target/`.

Skript vypíše ID behu. Pred sprístupnením výstupu porovná odtlačky
jednorazových UUID hesiel s nájdenými hodnotami v spojenom stdout a stderr
a v celom `target/` vrátane vnorených JAR a ZIP archívov. Táto kontrola
pokrýva heslá vygenerované testami. Diagnostický beh so zapnutým DEBUG
pre Testcontainers a samostatné regresie spúšťaj z koreňa postupne.

```bash
backend/scripts/verify-podman.sh --diagnostic
python3 -B backend/scripts/test_verify_podman.py -v
python3 -B backend/scripts/test_packaging.py -v
```

Testy balenia vyžadujú naplnenú lokálnu Maven cache po úspešnom builde.
V dočasných kópiách spustia priamo wrapper v offline režime s `-DskipTests`,
aby overili ochranu nezávisle od Surefire a Failsafe. Používajú rozdielne
syntetické heslá pre datasource a Flyway. Úplný `clean verify` zostáva povinný.

Pri TERM, INT, HUP alebo po 900 sekundách skript ukončí skupinu procesov
Mavenu. Po 20 sekundách môže vynútiť ukončenie. Timeout má kód 124.
Chybu upratovania hlási osobitne a úspešný build vtedy vráti nenulový kód.
Pri zlyhaní skontroluj ID behu a označené zdroje. Nepoužívaj plošné mazanie.

Na štandardnom Docker hostiteľovi s prístupným daemonom použi v čistom
checkoute bez lokálnych konfiguračných súborov v adresári `backend/`
priamo `./mvnw clean verify`. Ponechaj predvolené nastavenia
Ryuku. Pre Compose nahraď prvý prvok poľa príkazmi `docker compose`.
[Backend CI](../.github/workflows/backend-ci.yml) overuje Docker Compose
aj Testcontainers na samostatnom GitHub runneri. [Postup BOOT-006](../docs/engineering/BOOT-006.md)
vysvetľuje kontrolu výsledkov a rozsah zverejnených údajov.

Pri `package` aj `verify` aktivuje Maven v kroku zostavenia Quarkusu
`PackagingGuard`. Pred zápisom predvolených hodnôt do bajtkódu povolí
zo zdrojov typu `PropertiesConfigSource` iba interné zdroje Quarkusu
a projektový `application.properties`. Externé súbory vrátane dvojice
`config/application.properties` a `config/application-prod.properties`
alebo súboru cez `quarkus.config.locations` spôsobia chybu
`External properties rejected during packaging`. Spusti čistý build
z prázdneho pracovného adresára s `-f` a absolútnou cestou k POM alebo
použi lokálny launcher. Po zlyhaní nepoužívaj starší obsah `target/`.
Do `src/main/resources/` patria len verejné nastavenia. Externú konfiguráciu
s povereniami poskytni až pri spustení aplikácie alebo v režime `quarkus:dev`.

Surefire spúšťa testy nad dočasným PostgreSQL. Failsafe spustí samostatný
JVM fast-jar s ďalšou izolovanou databázou. Over XML v `target/surefire-reports`
a `target/failsafe-reports` vrátane počtu vykonaných testov. PostgreSQL má
dynamický port na loopbacku. Test výpadku dočasne zakáže pripojenia iba
v náhodne pomenovanej testovacej DB. Testovací súbor s vysokou prioritou
určuje pripojenie datasource aj Flyway. Failsafe kontroluje aj konfliktné
nastavenia s druhou syntetickou DB. Lokálne súbory `backend/config/application*.properties`
a Compose override môžu ovplyvniť konfiguráciu. Nepoužívaj pri testoch
skutočné vývojové ani produkčné prihlasovacie údaje.

Výstupom je celý adresár `backend/target/quarkus-app/`. Príkaz z backendu
je `java -jar target/quarkus-app/quarkus-run.jar`. Predvolený profil prod
vyžaduje neprázdne ZONE_DB_URL, ZONE_DB_USER a ZONE_DB_PASSWORD a vopred
riadené migrácie. Neaktívny datasource alebo konfliktné nastavenia pripojenia
zastavia štart. Na lokálne overenie balíka použi Failsafe. Produkčné
nasadenie nie je súčasťou tejto úlohy.

## Vypnutie a diagnostika

Po ukončení Quarkusu použi v pôvodnom shelli `"${compose[@]}" down`.
Bez `-v` zostanú dáta zachované. Neodstraňuj dev zväzok ani .env.

- Pri problémoch s JDK porovnaj `java --version`, `javac --version` a
  `./mvnw --version` v adresári backend.
- Over `systemctl --user status podman.socket` a
  `podman info --format '{{.Host.Security.Rootless}}'`. Nemeň oprávnenia
  socketov ani SELinux. Pri nedostupnom API najskôr vyrieš používateľský socket.
- Pri zlyhaní Compose over port a `config -q`. Plný výpis môže odhaliť heslo.
- Pri páde procesu skontroluj `podman ps -a --filter label=zone.run=ID`
  so skutočným ID behu. Pred zásahom over vlastníctvo kontajnera.
- Pri diagnostickom builde sa raz vyskytlo `Broken pipe` počas vytvárania
  kontajnera cez Testcontainers (RR-03). Upratovanie aj ďalší samostatný
  beh prešli. Pri opakovaní zaznamenaj ID behu, fázu zlyhania a výsledok
  upratovania. Testy sa automaticky neopakujú.
- Logy a testovacie výstupy pred zdieľaním skontroluj a odstráň citlivé údaje.
