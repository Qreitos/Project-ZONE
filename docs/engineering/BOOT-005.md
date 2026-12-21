# BOOT-005 — Akceptačné kritériá a výsledky technickej kontroly

**21. decembra 2026 · [GitHub issue #4](https://github.com/Qreitos/Project-ZONE/issues/4) · Backend Toolchain**

Kontrola potvrdila **49 z 50 kritérií** a všetkých päť bodov zadania na GitHube.
Pri AC-50 ostáva stav **NOT VERIFIED**. Vlastník schválil odklad praktickej
skúšky v Dockeri na [BOOT-006](../ROADMAP.md) podľa
[ADR-0001](../adr/ADR-0001-rootless-podman-local-development.md).
Následné praktické overenie AC-50 na Dockeri dokumentuje
[BOOT-006](BOOT-006.md). Výsledky nižšie zachytávajú stav pri BOOT-005.
Kontrola nezistila chybu, ktorá by bránila príprave zmien na staging.
Samotný staging vyžaduje samostatné schválenie vlastníka.

## Rozsah a pôvod výsledkov

- Vlastník potvrdil znenie a číslovanie AC-01 až AC-50 dňa 18. decembra 2026
  podľa sekcie 16 plánu *Phase 2 — Environment Preparation and Architecture Decision*.
  Issue #4 obsahuje päť nečíslovaných bodov. RR-01 bol dodatočnou bezpečnostnou podmienkou.
- Testovaná vetva `feature/boot-005-backend-toolchain` vychádzala z commitu
  `a0574785353529e33bc2be537ae0a95f8f00bd6d`. Implementácia ešte nebola
  v commite. Kontrolný bod obsahoval 5 upravených a 23 nových súborov
  a záznam o odstránení dvoch súborov `.gitkeep`. SHA-256 archívu zmien bol
  `ac248adb637f5e0d61281d6ee5aab853089f34ef391956b122d302c76ec2703a`.
- Testy prebehli v izolovaných kópiách backendu a konfigurácie Compose
  z kontrolného bodu. Kontrola potvrdila zhodu obsahu, oprávnení a odstránených
  ciest s pracovným stromom pred doplnením tejto dokumentácie.
- Kontrolujúci poznal výsledky z 18. decembra. Pri AC-02 a AC-06 sa oprel
  aj o pôvodné záznamy. Samostatný subagent kontrolu nevykonával.

## Vyhodnotenie zadania na GitHube

| Bod zadania | Stav | Dôkaz |
| --- | --- | --- |
| Pripnúť Maven Wrapper, Quarkus BOM a digest obrazu PostgreSQL 18.7 | PASS | AC-06, AC-09, AC-10 a AC-16 |
| Overiť rootless Podman Compose, lokálne porty a trvalé úložisko | PASS | Po opätovnom vytvorení kontajnera ostal záznam V1 zachovaný. Port bol dostupný iba na loopbacku. |
| Overiť JDBC, Flyway, liveness a readiness vrátane obnovy databázy | PASS | AC-20 až AC-26 vrátane kontrolovaného výpadku |
| Spustiť izolované testy PostgreSQL a overiť zostavený JVM balík cez Maven | PASS | Oba behy dokončili 6 testov Surefire a 13 testov Failsafe bez chýb a preskočených testov. |
| Overiť upratanie, tajomstvá a ignorované súbory a zdokumentovať lokálne prostredie | PASS | AC-33 až AC-37, AC-44, AC-45 a opakované overenie RR-01 |

## Nálezy po druhom opravnom cykle

### RR-01 — Únik hesiel do artefaktu · HIGH · uzavreté pre overené scenáre

[Regresné testy balenia](../../backend/scripts/test_packaging.py) spustili priamo
Maven Wrapper s `-DskipTests`. Overili odmietnutie dvojice základného a profilového
súboru pri `package`, odmietnutie explicitného `quarkus.config.locations` pri
`clean verify` a úspešné balenie bez uloženia značiek z `.env`.

Pri ďalšom priamom `clean verify` so zapnutými testami obsahovali externé súbory
`config/application.properties` a `config/application-prod.properties` dve rôzne
syntetické heslá pre Flyway a datasource. Po šiestich úspešných testoch Surefire
[PackagingGuard](../../backend/src/main/java/io/github/qreitos/projectzone/backend/PackagingGuard.java)
odmietol balenie. Maven skončil s očakávaným kódom 1 pred vytvorením
`generated-bytecode.jar` a pred fázou Failsafe. Rekurzívna kontrola 33 výstupov
vrátane logu nenašla ani jednu značku. Kontrola odtlačkov v launcheri pokrýva
známe testovacie heslá vo formáte UUID.

### RR-02 — Súbeh launcherov · MEDIUM · uzavreté pre lokálny launcher

Počas štandardného buildu [launcher](../../backend/scripts/verify_podman.py)
odmietol druhé spustenie v tej istej pracovnej kópii ešte pred štartom Mavenu.
Druhý proces skončil s kódom 1. Následný diagnostický beh získal zámok.
Priamy Maven tento zámok nepoužíva. Súbežné buildy so spoločným `target/`,
z ktorých aspoň jeden používa priamy Maven, zostávajú nepodporované.

### RR-03 — Podman Broken pipe · LOW · sledovať

Pri vytváraní kontajnera počas staršieho diagnostického behu nastala chyba
`Broken pipe`. Pri kontrole 21. decembra sa nezopakovala. Príčina zostáva
neznáma. Testy sa automaticky neopakovali. Pri opakovaní chyby treba zaznamenať
identifikátor behu, fázu zlyhania a výsledok upratovania.

## Vykonané kontroly

[Lokálny postup](../../backend/README.md) opisuje požiadavky a spúšťanie
z koreňa repozitára. Priame príkazy `./mvnw` sa spúšťali v izolovaných kópiách
adresára `backend/` s dočasným domovom JVM a lokálnou Maven cache.
Zástupný údaj `<cache>` označuje cestu k lokálnemu repozitáru Mavenu.
Testy používali iba syntetické prihlasovacie údaje.

| Príkaz alebo postup | Výsledok |
| --- | --- |
| `python3 -B backend/scripts/test_verify_podman.py -v` | 8/8 vrátane súbehu, signálov a zlyhania upratovania |
| `python3 -B backend/scripts/test_packaging.py -v` | 3/3 |
| `backend/scripts/verify-podman.sh` | 19/19, 3 odtlačky hesiel, 14 266 výstupov bez nálezu |
| `backend/scripts/verify-podman.sh --diagnostic` | 19/19, 3 odtlačky hesiel, 14 266 výstupov bez nálezu |
| Priamy `./mvnw -B -ntp -o -Dmaven.repo.local=<cache> clean verify` s externými syntetickými hodnotami | Očakávané odmietnutie podľa RR-01, upratanie potvrdené |
| `podman-compose` 1.6.0 v samostatnom projekte, `config -q`, `up -d --wait --wait-timeout 90 postgres`, `down` | Dva cykly na vlastnom zväzku s následným odstránením testovacích zdrojov |
| `./mvnw -B -ntp -o -Dmaven.repo.local=<cache> quarkus:dev -Ddebug=false -Dquarkus.console.enabled=false` | Dva štarty, osem odpovedí HTTP 200 UP a 18 skontrolovaných výstupov pri každom štarte |
| `git diff --check`, `git diff --cached --exit-code`, `git check-ignore`, `sha256sum --check` | Bez novej odchýlky |

Oba úspešné behy Mavenu vykonali rovnakých 19 testov. Spolu s 11 testami
v Pythone prešlo 30 rôznych automatizovaných testov. Pred testami aj po nich
sa zhodovali odtlačky identifikátorov 6 kontajnerov, 46 zväzkov a 6 sietí.

## Matica schválených kritérií

### A. Repozitár a toolchain

| ID | Schválené kritérium | Stav | Dôkaz |
| --- | --- | --- | --- |
| AC-01 | Implementácia vznikne na samostatnej vetve z aktuálneho main. | PASS | Vetva a lokálny `main` mali rovnaký HEAD. Audit 21. decembra potvrdil zhodu aj s vetvou `main` na GitHube. |
| AC-02 | Dokumentácia sa zmení iba v samostatne schválenom rozsahu. | PASS | Kontrola diffu oproti schválenému rozsahu z 18. decembra vrátane ADR-0001 a oboch README. Vlastník schválil uloženie matice a výsledkov 21. decembra. |
| AC-03 | Unity projekt zostane nezmenený. | PASS | Git nehlásil zmeny ani nesledované súbory v `game/`. GDD ostal bez zmien. |
| AC-04 | Java a javac používajú JDK 25. | PASS | `java -version` a `javac -version` uviedli verziu 25.0.5.1. |
| AC-05 | Maven Wrapper používa JDK 25. | PASS | `./mvnw -o -v` uviedol Java 25.0.5.1. |
| AC-06 | Maven distribúcia a wrapper sú pripnuté a overené. | PASS | Wrapper 3.3.4, Maven 3.9.16 a `distributionSha256Sum` v [nastaveniach](../../backend/.mvn/wrapper/maven-wrapper.properties). SHA-256 oboch skriptov sa zhoduje so záznamom z 18. decembra. Overenie 21. decembra použilo lokálnu cache. |
| AC-07 | Rootless Podman funguje pod bežným používateľom. | PASS | Podman 5.8.9, rootless API, používateľ bez práv root. |
| AC-08 | Podman Compose vykoná požadované operácie. | PASS | V samostatnom projekte prešli `config -q` a dva cykly `up --wait` a `down`. |

### B. Backend

| ID | Schválené kritérium | Stav | Dôkaz |
| --- | --- | --- | --- |
| AC-09 | Schválený Quarkus 3.40 patch je pripnutý cez BOM. | PASS | [POM](../../backend/pom.xml) importuje `quarkus-bom` 3.40.2.1. |
| AC-10 | Quarkus Maven Plugin používa zhodnú verziu. | PASS | `quarkus-maven-plugin` používa rovnakú premennú `quarkus.version`. |
| AC-11 | Java compilation release je 25. | PASS | `maven.compiler.release` má hodnotu 25. `PackagingGuard.class` má verziu 69. |
| AC-12 | Backend tvorí jeden modulárny monolit. | PASS | Jeden Maven modul a jeden výstup quarkus-app. |
| AC-13 | Projekt neobsahuje nepotrebné ukážkové endpointy. | PASS | V src/main/java nie sú ukážkové HTTP zdroje. |
| AC-14 | Projekt neobsahuje ORM ani H2. | PASS | POM a 148 JAR v quarkus-app bez Hibernate ORM a H2. |
| AC-15 | JVM artifact sa zostaví a spustí. | PASS | Štandardný aj diagnostický build vytvorili JVM balík. HealthEndpointIT a PackagedStartupIT prešli. |

### C. Databáza

| ID | Schválené kritérium | Stav | Dôkaz |
| --- | --- | --- | --- |
| AC-16 | PostgreSQL používa schválenú verziu a image digest. | PASS | [Compose](../../infrastructure/compose/compose.yaml) a [Testcontainers](../../backend/src/test/java/io/github/qreitos/projectzone/backend/support/PostgreSqlTestResource.java) používajú rovnaký digest. PostgreSQL hlási `server_version_num` 180007. |
| AC-17 | Vývojová DB používa vlastný named volume. | PASS | Po znovuvytvorení kontajnera s vlastným pomenovaným zväzkom zostal záznam V1 identický. |
| AC-18 | Vývojová DB používa iba loopback binding. | PASS | `podman port` potvrdil `127.0.0.1:15432`. Testcontainers vyžaduje iný port na loopbacku. |
| AC-19 | PostgreSQL healthcheck prejde. | PASS | Stav healthy pri oboch štartoch Compose. |
| AC-20 | Autentifikované JDBC spojenie funguje. | PASS | [DatabaseSmokeTest](../../backend/src/test/java/io/github/qreitos/projectzone/backend/DatabaseSmokeTest.java) overil JDBC, používateľa, názov DB a odmietnutie nesprávneho hesla. |
| AC-21 | Flyway inicializuje prázdnu DB. | PASS | Pred prvým štartom chýbala história migrácií. Po štarte sa overila úspešná [V1](../../backend/src/main/resources/db/migration/V1__initialize_backend.sql). |
| AC-22 | Flyway validate prejde. | PASS | Testy migrationIsValidAndIdempotent a detectsChecksumMismatch prešli. |
| AC-23 | Opakovaný štart neaplikuje V1 druhýkrát. | PASS | Po dvoch štartoch a opätovnom vytvorení kontajnera zostal jeden úspešný záznam V1 s rovnakým časom a kontrolným súčtom. |
| AC-24 | Nevzniknú herné databázové tabuľky. | PASS | SQL dopyt potvrdil nula herných tabuliek v schémach public a zone. |

### D. Testovanie

| ID | Schválené kritérium | Stav | Dôkaz |
| --- | --- | --- | --- |
| AC-25 | Liveness endpoint vracia UP. | PASS | HealthEndpointTest, HealthEndpointIT a oba dev štarty. Liveness zostala UP aj pri výpadku testovacej DB. |
| AC-26 | Readiness reflektuje dostupnosť databázy. | PASS | `readinessTracksDatabaseAvailability` overil HTTP 503 DOWN a návrat na HTTP 200 UP do 20 sekúnd. |
| AC-27 | Testcontainers používa reálny PostgreSQL. | PASS | Skutočný PostgreSQL 18.7 cez Testcontainers v oboch overeniach. |
| AC-28 | Testovacia DB je izolovaná od dev prostredia. | PASS | Náhodná databáza, port odlišný od 15432 a úspešný test `conflictingSourcesCannotRedirectMigration` v [PackagedStartupIT](../../backend/src/test/java/io/github/qreitos/projectzone/backend/PackagedStartupIT.java). |
| AC-29 | Dev Services nevytvárajú duplicitnú DB. | PASS | `DatabaseSmokeTest` overil, že Dev Services pre datasource aj Compose sú vypnuté. |
| AC-30 | Testy fungujú bez bežiacej dev databázy. | PASS | Oba buildy prešli pred vytvorením dočasného Compose projektu. Port 15432 bol potom voľný. |
| AC-31 | `./mvnw clean verify` s príslušnou runtime konfiguráciou prejde. | PASS | Štandardný aj diagnostický clean verify skončili s kódom 0. XML potvrdili 6 a 13 testov na jeden beh. |
| AC-32 | Packaged JVM smoke test prejde. | PASS | HealthEndpointIT a 12 prípadov PackagedStartupIT prešli v oboch behoch. |
| AC-33 | Vlastné testovacie zdroje sú po testoch bezpečne upratané. | PASS | Launcher overil upratanie podľa identifikátora behu. Dočasný Compose projekt a vlastný zväzok boli odstránené. |
| AC-34 | Repozitár neobsahuje skutočné secrets. | PASS | Kontrola 28 zmenených a nových súborov nezistila reálne tajomstvá. `.env.example` má prázdnu hodnotu. Kontrola syntetických značiek je opísaná pri RR-01. |
| AC-35 | Generované súbory a lokálne konfigurácie sú ignorované. | PASS | `git check-ignore` potvrdil 19 ignorovaných a 14 viditeľných ciest. |
| AC-36 | Backend README obsahuje reprodukovateľný postup. | PASS | Dokumentované skripty prešli v izolovanej kópii. Pri samostatnom dev teste sa použil dočasný názov projektu, syntetické heslo, offline režim a vypnutá interaktívna konzola. |
| AC-37 | Kontroly a výsledky sú zdokumentované. | PASS | Tento dokument, [backend README](../../backend/README.md) a ADR-0001 opisujú postup, výsledky a limity. |
| AC-38 | BOOT-006 a API-001 zostávajú samostatnými úlohami. | PASS | Bez implementácie CI, API, autentifikácie a herných tabuliek. |

### E. Podman

| ID | Schválené kritérium | Stav | Dôkaz |
| --- | --- | --- | --- |
| AC-39 | Používateľský Podman socket je dostupný. | PASS | Overenie vlastníctva, oprávnení a inode používateľského socketu. |
| AC-40 | Docker-compatible API odpovedá. | PASS | API 1.44 odpovedalo na `_ping` a identifikovalo Podman Engine. |
| AC-41 | Testcontainers úspešne komunikuje s Rootless Podmanom. | PASS | Testcontainers zvolil overený socket a spustil PostgreSQL. |
| AC-42 | Podman konfigurácia je izolovaná na konkrétny proces. | PASS | Launcher spúšťa Maven s oddeleným prostredím a dočasným domovom JVM. |
| AC-43 | Ryuk nie je globálne vypnutý pre Docker ani CI. | PASS | Vypnutie Ryuku platilo pre lokálne testovacie podprocesy. V prostredí review nebolo globálne nastavené. |
| AC-44 | Cleanup je overený aj po zlyhaní experimentu. | PASS | Po očakávanom zlyhaní priameho clean verify sa skontrolovali zvyšné zdroje. Prešli aj simulácie chyby upratovania. |
| AC-45 | Existujúce kontajnery a volumes zostanú zachované. | PASS | Odtlačky identifikátorov sa pred testami a po nich zhodovali. Zväzok `zone-dev_postgres_data` ostal zachovaný. |
| AC-46 | SELinux zostane Enforcing. | PASS | Priama kontrola na hostiteľovi pred testami aj po nich potvrdila `Enforcing`. |
| AC-47 | Docker Engine nebude počas lokálnej validácie aktivovaný. | PASS | Služba `docker.service` bola pred testami aj po nich neaktívna. Socket bol už pred testom aktívny, bez oprávnenia na zápis. Testy používali Podman. |
| AC-48 | Compose konfigurácia nevyžaduje Podman-only rozšírenia pre základné služby. | PASS | V compose.yaml sa nevyžadujú rozšírenia poskytovateľa. Praktický test s Dockerom patrí pod AC-50. |
| AC-49 | Používajú sa plne kvalifikované OCI image referencie. | PASS | Compose aj Testcontainers používajú `docker.io/library/postgres` s digestom. |
| AC-50 | Praktická Docker kompatibilita bude overená samostatne v schválenom Docker alebo CI prostredí. | NOT VERIFIED | Odklad na BOOT-006 (DEFERRED) je schválený podľa issue #4 a ADR-0001. Praktický test v Dockeri neprebehol. |
