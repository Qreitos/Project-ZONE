# Technical Design Document

**Verzia:** 1.0 – základný TDD uzavretý; implementačná roadmap MVP v1.0  
**Dátum:** 17.12.2026  
**Nadväzuje na:** GDD v1.3  
**Stav:** Unity 6.7 LTS, URP, výkonnostné ciele, FishNet, dedikovaný Linux server, 30 Hz s testom 60 Hz, lokálny vývoj a neskôr VPS sú schválené; vlastné hráčske servery boli zrušené. Quarkus 3.40 LTS, Java 25 LTS, PostgreSQL, modulárny monolit, Rootless Podman a Podman Compose sú schválené; Spring Boot bol nahradený. Zásady dátového modelu a perzistencie sú schválené; schválené sú tiež modulárne GameObjects + čisté C#, manuálna DI, uGUI a jedna mapová scéna MVP. Komunikácia Opus + FishNet a základné herné komunikačné pravidlá schválené. Sieťová simulácia a jej schválené počiatočné parametre sú v kap. 10. Steam Authentication od začiatku, OAuth2 Client Credentials pre servery, iba serverový anti-cheat a bezpečnostné zásady sú schválené. GitHub Actions + GameCI, hybridný runner, GitHub Flow, 80 % coverage kritických doménových modulov, povinné kritické scenáre a manuálne schválenie produkčného nasadenia sú schválené. Pravidlá spolupráce s Codexom sú schválené. Implementačná roadmap MVP je východiskový plán (poradie a odhady revidovať po prototypoch). Detailná schéma, politika obnovy, implementácia bezpečnosti, konkrétne workflow a otvorené balančné pravidlá sa dopracujú pred príslušnou úlohou. Inštalácia Editora a merania zatiaľ neoverené. Verzia 1.0 znamená základný plán vývoja, nie hotovú implementáciu ani uzavretie všetkých otvorených detailov.

## 1. Ciele a technické obmedzenia

- Unity, C#, PC, 3D multiplayerová survival horror FPS s PvPvE.
- Priorita: atmosféra, stabilita, nízka hardvérová náročnosť, konzistentná perzistencia.
- Prvá mapa Zabudnuté mesto (0,25 km²); skupiny do 4, testy 4–6 hráčov, neskôr validácia 12 hráčov.
- Technický prototyp začne sieťovou greybox scénou; detailná grafika až po overení základných mechaník.

## 2. Vývojové zariadenia (potvrdené)

| Parameter | Notebook | Desktop |
|---|---|---|
| OS | Fedora 44 | Windows (verzia neurčená) |
| CPU | AMD Ryzen 7 5700U | Intel Core i7-7700K |
| GPU | Integrovaná AMD Radeon Lucienne | GTX 980 Ti |
| RAM | 40 GB (zdieľaná s iGPU) | 16 GB |

VS Code s Codex rozšírením a Codex CLI sú nainštalované. GitHub repozitár existuje; jeho URL, obsah a prístup nie sú potvrdené v tomto prostredí. Unity Hub je nainštalovaný na Linuxe; inštalácia a funkčnosť Editora zatiaľ nepotvrdené.

Notebook je primárny vývojový stroj a test nízkospektrálnych grafických nastavení. Domáci desktop je referenčný starší dedikovaný GPU pre Windows klienta. Toto nie sú finálne minimálne hardvérové požiadavky.

## 3. Technické rozhodnutia

| Oblasť | Návrh |
|---|---|
| Engine (schválené) | Unity 6.7 LTS (6000.7.x), najnovší dostupný stabilný patch, po teste zafixovať na oboch strojoch |
| Záložná verzia | Unity 6.3 LTS, len pri nekompatibilite preverenej testom |
| Render pipeline (schválené) | URP, Universal 3D template |
| Rendering | Východiskovo Forward; Forward+/Deferred vyhodnotiť meraním |
| Grafické API | Windows D3D11 ako základný kandidát; Linux Vulkan, OpenGL Core ako diagnostická alternatíva, overiť na zvolenej verzii URP |
| Klient | Windows x86-64 ako prvotná cieľová hráčska platforma; Linux klient pre vývojové testy, distribúcia Linux hráčskeho buildu zatiaľ otvorená |
| Server (schválené) | Autoritatívny Linux x86-64 Dedicated Server, FishNet, lokálny vývoj a neskôr VPS; iba oficiálne herné servery |
| Zdrojový kód | C#, Git, Git LFS, VS Code a Codex |

Unity 6.7 LTS uvádza podporu Linux Editora na Ubuntu 24.04 a 26.04, nie Fedora 44. Unity poskytuje RPM postup pre Hub na Fedora bez garancie funkčnosti. Najprv prakticky otestovať natívne prostredie. Pri blokujúcej nekompatibilite zvážiť Ubuntu (samostatná podporovaná inštalácia) alebo presun Editora na Windows; Fedory sa zatiaľ netreba vzdávať.

### 3.1 Schválené výkonnostné ciele a navrhované grafické presety

| Parameter | Low / notebook | Medium / desktop |
|---|---|---|
| Rozlíšenie testu | 1280 × 720 | 1920 × 1080 |
| Výkonnostná cieľová hodnota | 30 FPS (33,3 ms) | 60 FPS (16,7 ms) |
| Render scale | 0,7–1,0 podľa merania | 0,8–1,0 podľa merania |
| Tiene | Kratšia vzdialenosť, nízke rozlíšenie | Stredná kvalita |
| Efekty | Obmedzené, lacná hmla | Škálovateľná hmla a postprocessing |

Rozlíšenia a cieľové FPS sú schválené; ostatné nastavenia sú návrhy na testovanie standalone klienta, nie predpoveď FPS ani garancia finálneho výkonu. Merania v greyboxe a reprezentatívnej scéne s NPC a multiplayerom budú oddelené. Zaznamenávať CPU/GPU frame time, pamäť a 1 % low FPS; rozpočty CPU/GPU, geometrie a textúr určiť po profile. Zapnuté tiene, osvetlenie a hmla nesmú meniť pravidlá viditeľnosti tak, aby nízke nastavenia poskytovali neprimeranú PvP výhodu.

Použiť LOD, occlusion culling, rozumné vzdialenosti tieňov, jednoduché materiály, limit dynamických svetiel a škálovateľné efekty. Pokročilá objemová hmla v URP vyžaduje samostatné riešenie a profilovanie; v prototypovej fáze postačí lacná hmla.

## 4. Príprava vývojového prostredia

1. Overiť Git, Git LFS, grafický ovládač Mesa, Vulkan a voľné miesto na SSD; odporúčaný pracovný priestor pre začiatok približne 60–100 GB podľa obsahu a buildov.
2. Unity Hub na Fedore je podľa vývojára nainštalovaný (bez oficiálnej podpory Fedory). Pri pracovnom notebooku dodržať pravidlá organizácie; možnosť AppImage bez root práv je v dokumentácii Hubu.
3. Prihlásiť sa do Unity Hub a aktivovať vhodnú licenciu. Nainštalovať 6.7 LTS, moduly pre Windows a Linux klienta a Linux Dedicated Server podľa dostupnosti na danom hoste.
4. Najskôr vytvoriť dočasný Universal 3D smoke-test mimo repozitára. Overiť štart, import, Play Mode a standalone build, grafické API, jednoduchú scénu a logy. Až potom založiť alebo pridať produkčný Unity projekt do existujúceho repozitára.
5. Na Windows nainštalovať identický patch. Overiť natívny Windows build s grafickým API D3D11.
6. Repozitár: pred zmenami skontrolovať históriu, existujúce súbory a git status; neprepisovať aktuálny obsah. Použiť Unity .gitignore, verziovať Assets aj .meta, Packages a ProjectSettings a dokumentáciu. Necommitovať Library, Temp, Logs, buildy ani tajné údaje. Git LFS nakonfigurovať pre veľké binárne assety pred ich prvým commitom. Nekonfigurovať LFS na bežné .unity/.prefab YAML súbory bez dôvodu.
7. Pravidlá Codexu v AGENTS.md; malé úlohy, kontrola diffu a testov, žiadne nevyžiadané aktualizácie Unity alebo balíkov. Pri súborových cestách rešpektovať case sensitivity Linuxu.

## 5. Multiplayerová architektúra

### 5.1 Topológia a zodpovednosti

- Schválené: autoritatívny dedikovaný Linux x86-64 Unity server bez grafiky. Produkčné expedície prevádzkuje iba prevádzkovateľ hry. Vlastné hráčske servery nie sú súčasťou produktu. Expedície nebudú prevádzkované hráčskym klientom; lokálny host režim je pomocný pri vývoji, nie náhrada testu dedikovaného servera.
- Jeden proces na expedíciu ako východiskový model; kapacitu viacerých procesov na jednom stroji overiť meraním. Server čaká na hráčov, spustí časovaný stav expedície, simuluje NPC, loot, emisie a extrakcie, uloží výsledky a ukončí reláciu. Pravidlá neskorých vstupov zostávajú v GDD otvorené.
- Klient posiela zámery a vstupy, nie autoritatívne výsledky. Server validuje pohyb, interakcie, boj, výbavu v expedícii, loot, smrť, AI, emisie a extrakciu. Klient zabezpečuje vstup, grafiku, zvuk, predikciu vlastného pohybu, interpoláciu ostatných entít a UX.
- Backend spravuje autentifikáciu, relácie, matchmaking, inventár mimo expedície, menu, individuálny progres a perzistenciu. Klient nikdy nepristupuje priamo do databázy; game server odovzdáva výsledok cez autentifikované backend rozhranie. Transakcie vstupu a výsledku musia byť idempotentné a brániť súbežnému použitiu výbavy; detailná špecifikácia v ďalšej kapitole.
- Hlasové audio oddeliť od prenosu herného stavu. Server autoritatívne vyhodnocuje dostupnosť rádia, kanál a herné oprávnenia komunikácie; hlasový systém musí tieto podmienky vynucovať, nie spoliehať sa iba na stíšenie na klientovi. Schválené Opus + FishNet a dynamický dosah rádia podľa zariadenia a prostredia; konkrétne balančné hodnoty otvorené.

### 5.2 Porovnanie frameworkov

| Framework | Plus pre FPS | Obmedzenie |
|---|---|---|
| FishNet | Predikcia, autoritatívne dedikované servery a vlastný hosting bez CCU poplatku frameworku | Raycast collider rollback je Pro funkcia; projektily môžu použiť iný prístup; zvolenú verziu a licenciu preveriť |
| Mirror | Dedikovaný server, lag compensation | Dokumentácia označuje predikciu za experimentálnu |
| NGO | Klasický GameObject workflow a integrácia s Unity | Dokumentácia 2.4.2 opisuje anticipation bez plného rollback/replay; stav konkrétnej novšej verzie ešte overiť |
| Netcode for Entities | ECS/DOTS workflow, predikcia, historická fyzika | Vyššia implementačná komplexnosť pre tento rozsah |
| Photon Fusion 2 | Predikcia, server mode, lag compensation | Photon plán a CCU limity, závislosť od ekosystému; výpočtový hosting dedikovaného servera sa zabezpečuje zvlášť |

Schválený framework: FishNet. Schválený postup: klasické GameObjects, najprv FishNet Free, následne rozhodnúť o Pro podľa výsledku balistiky a požiadaviek na lag compensation. Fusion 2 je záložný kandidát. Nevyžaduje sa nákup ani definitívna verzia pred testom. Hodnotenie je kvalitatívne, nejde o benchmark. Kompatibilita s konkrétnym patchom 6000.7.x musí byť prakticky potvrdená; balík po overení pripnúť na konkrétnu verziu. Gameplay a doménovú logiku oddeliť od sieťového adaptéru tam, kde to má prínos, bez snahy vytvoriť predčasne univerzálny framework.

### 5.3 Východiskové sieťové parametre (návrh)

- Schválená serverová simulácia: 30 Hz na prototyp; zmerať 60 Hz na reprezentatívnej scéne. Tick rate nezávisí od FPS klienta. Frekvenciu snapshotov, fyzikálny krok, interpoláciu a maximálnu kompenzáciu latencie doladiť podľa vybraného frameworku.
- Pohyb: client-side prediction s korekciou serverom a interpoláciou vzdialených entít. Server kontroluje vstupy a platné prechody stavov.
- Boj: serverom vyhodnotená projektilová balistika; predikované lokálne efekty nemajú potvrdiť zásah. Kompenzácia latencie musí zohľadniť čas letu projektilov a obmedziť príliš dlhý rollback; nejde o nahradenie projektilovej balistiky hitscanom.
- Prenos: správy pre časovo citlivé stavy a vstupy podľa potreby bez spoľahlivého doručenia so sekvenciami; inventár, lifecycle a výsledky spoľahlivo s validáciou a idempotenciou. Neposielať celé údaje vzdialených entít každému hráčovi; interest management podľa relevantnosti, až po overení funkčnosti základnej synchronizácie.
- Lokálny prototyp: LAN alebo localhost, Linux headless server + dva klienty (Windows/Linux); ďalšie testy 4–6 a potom 12 hráčov. Simulované RTT 0/50/100/150 ms, jitter a strata 0/1/3 %, merať korekcie, odchýlky, CPU, čas ticku, pamäť a prenos. Konkrétne akceptačné tolerancie určíme po meraní.
- Minimálny test: pripojenie, synchronizácia pohybu a kolízií, serverom potvrdený zásah a smrť, súbežný pokus o zdvihnutie rovnakého predmetu (jediný vlastník), platná a neplatná extrakcia, konzistentný stav po ukončení relácie. V ďalšej fáze otestovať hlasové kanály a deaktiváciu rádia; hlas nesmie blokovať simuláciu.

## 6. Prevádzka oficiálnych serverov (schválený rozsah)

- Iba oficiálne dedikované servery prevádzkované tvorcom hry. Vlastné hráčske a komunitné servery sú výslovne zrušené z MVP aj dlhodobého plánu; hráčom sa nebude distribuovať serverový build na vlastný hosting.
- Lokálny dedikovaný server ostáva súčasťou vývoja a testovania, neskôr VPS.
- Navrhovaný model: spoločná oficiálna ekonomika, perzistencia a individuálny profil hráča naprieč oprávnenými oficiálnymi expedíciami. Žiadny výber komunitného prostredia ani samostatný komunitný inventár.
- Vývoj, testy a produkcia majú oddelené databázy a poverenia. Produkčný backend prijíma výsledky len od autorizovaných oficiálnych serverov.
- Matchmaking a interná evidencia dostupných serverov ostávajú. Verejný browser komunitných serverov, používateľská distribúcia serverových buildov a správa komunitných pravidiel sa odstraňujú. Spôsob výberu oficiálnych expedícií, moderovanie a prevádzková správa sa dopracujú neskôr.

## 7. Backend a perzistencia

### 7.1 Technológie a architektúra
- Schválené: Quarkus 3.40 LTS, Java 25 LTS, PostgreSQL, modulárny monolit, lokálne Rootless Podman a Podman Compose; Spring Boot bol nahradený. BOOT-005 používa Maven Wrapper, JVM fast-jar, Quarkus REST Jackson, JDBC PostgreSQL, Flyway a SmallRye Health. Navrhované zostávajú Hibernate ORM s Panache repository pattern, Hibernate Validator, SmallRye OpenAPI, OIDC a Micrometer. Pripnúť podporovaný patch a verzie rozšírení po smoke teste s JDK 25; sledovať koniec údržby vetvy. Unity klient a server používajú C# a komunikujú s Java backendom cez verzované JSON/REST kontrakty. OpenAPI ako kontrakt na generovanie alebo validáciu klientskych DTO. Žiadna závislosť Unity od Java runtime alebo ORM.
- Schválená architektúra: modulárny monolit: Authentication, PlayerProfiles, Inventory, Economy, Expeditions, Matchmaking, ServerRegistry, Quests, Administration. Jedna backendová aplikácia a jedna databáza pre produkčnú službu (vývojové a testovacie inštancie oddelené); nezavádzať mikroservisy, Redis a Kubernetes bez potreby.
- Schválené: lokálny vývoj na Fedore používa Rootless Podman a Podman Compose s prenositeľnými OCI obrazmi a kompatibilitou s Docker Compose podľa [ADR-0001](adr/ADR-0001-rootless-podman-local-development.md). Game server je samostatný Unity proces, nie súčasť webovej aplikácie. Produkčné nasadenie na VPS a meranie kapacity; poskytovateľ, zálohovanie a rozpočet sa ešte navrhnú.
- Klient komunikuje s lobby API cez HTTPS, potom s prideleným game serverom cez FishNet. Backend vydá krátkodobý, jednorazovo použiteľný join ticket viazaný na hráča, konkrétnu reláciu a oprávnený server; server overí a spotrebuje ticket. Game server komunikuje s API oddelenou serverovou identitou. Serverová autentifikácia nesmie byť založená na tajomstve distribuovanom hráčskym klientom.
- Prihlásenie: schválené Steam Authentication od začiatku; izolovaný test adapter iba pre dev/test. Service accounts OAuth2 Client Credentials, detail kap. 11. Žiadne vlastné heslá; autorizácia každého endpointu a krátkodobé tokeny.

### 7.1.1 Navrhované implementačné zásady Quarkus
- Klasický JDBC/Hibernate ORM na začiatok, bez povinného reactive stacku. Native Image len pri merateľnej potrebe. Použiť transakčné aplikačné služby, oddelené moduly v Java balíkoch a test hraníc modulov (napr. ArchUnit). Navrhované monorepo: game/, backend/, contracts/, infrastructure/, docs/, AGENTS.md.
- Quarkus 3.40 LTS: podľa release prehľadu overeného 17.12.2026 je komunitná údržba do 30.09.2027. Počas vývoja plánovať aktualizáciu podporovanej vetvy, neviazať sa navždy na 3.40.

### 7.2 Dátový model (schválené zásady; implementačné detaily návrh)

Schválené rozhodnutia:
- Oddelenie ItemDefinition a ItemInstance; UUID jednotlivých inštancií a stackov.
- Spoločný verzovaný JSON katalóg; relačné jadro a typované JSONB pre špecifické stavové údaje.
- Hierarchické kontajnery a kombinovaný inventár; jeden herný profil na účet v MVP.
- Transakčná rezervácia loadoutu, idempotentné spracovanie výsledkov expedícií, audit inventára a ekonomiky.
- Periodické checkpointy významných herných údajov; presná frekvencia, úschova a politika obnovy zatiaľ návrh.


- Accounts/Identities (id, externá identita), PlayerProfiles (account_id), ItemDefinitions (id, verzia katalógu, statické parametre), ItemInstances (unikátne id, definition_id, stav, množstvo, vlastník/kontajner/expedícia), Containers (typ, rozmery, vlastník), InventorySlots (pozícia, rotácia), Wallets (celočíselná mena), CurrencyLedger, Quests/QuestProgress, ExpeditionSessions, ExpeditionParticipants, ExpeditionResults, ItemAuditEvents.
- Definície predmetov majú trvalé ID a verzovaný serverový katalóg; schváleným primárnym zdrojom je spoločný JSON katalóg (pozri 7.2.2), Unity ScriptableObjects slúžia na klientsku prezentáciu. Runtime inštancie sú oddelené od definícií. Klient nemôže určovať cenu, raritu, povolené sloty ani stav predmetu. Žiadne zdieľané referencie na mutable ScriptableObject ako uložený predmet.
- Stav zbrane, nabitie, zásobník, munícia, životnosť, pozícia v kontajneri sa zachovajú podľa potreby mechaník. Presný model vnorených kontajnerov, stackovania a artefaktov navrhnúť samostatne.
- Primárne/cudzie kľúče, unikátne obmedzenia, kontrola nezáporných množstiev a meny; transakčné kontrolovanie vlastníctva, kapacity a kolízií mriežky. Zmena vlastníctva nie kopírovanie položky. Audit udalostí pri vytvorení, presune, predaji a zániku hodnotných inštancií.
- Databáza nie je herná simulácia: pohyb, NPC a dočasný loot ostávajú v pamäti game servera; ukladať vybrané trvalé zmeny a bezpečnostné checkpointy, nie každý tick.

### 7.2.1 Konceptuálna relačná schéma (návrh)

| Entita | Kľúče a hlavné atribúty | Poznámka |
|---|---|---|
| accounts | account_id UUID, externý provider+subject (unique), status | Účet, nie herné údaje |
| player_profiles | profile_id UUID, account_id FK unique, display_name, version | Jeden profil na účet v MVP; nezávislé vývojové DB |
| wallets | profile_id PK/FK, balance bigint, version | Celé jednotky hernej meny |
| item_definitions | definition_id stabilný string, catalog_version, typ, rozmery, hmotnosť v gramoch, stack_limit, rarity, base_price | Immutable verzie katalógu; PK môže byť zložený z ID a verzie |
| item_instances | item_id UUID, definition_id+version FK, quantity, immutable origin, version, status | Každá samostatná položka alebo stack má jedno ID, nie každá guľka |
| item_state | item_id FK, typované stavové údaje podľa kategórie | Zbrane: stav, komora, stav údržby; zásobník: usporiadané typy a množstvá munície; elektronika: infekcia/stav; typované JSONB pre zriedkavé údaje s validáciou a verziou schémy, nie univerzálny EAV |
| containers | container_id UUID, typ, grid_width, grid_height, rodičovský predmet alebo koreň u hráča/expedície | Vnorené batohy, vesty, zásobníky, chránený kontajner; väzba bez cyklov |
| item_locations | item_id PK/FK, container_id alebo slot/expedícia, grid_x, grid_y, rotation | Práve jedno aktuálne logické umiestnenie každého aktívneho predmetu; lokácie s kontrolovanými typmi a FK |
| expedition_sessions | expedition_id UUID, server_id, server_epoch, catalog_version, state, started_at, deadline_at | Vyhradená relácia a jej autorita |
| expedition_participants | expedition_id+profile_id PK, status, reservation_id, version | Najviac jedna aktívna účasť na profil |
| expedition_items | expedition_id+item_id PK, origin, settlement_state | Evidencia predmetov zverených expedícii a potvrdených návratov; databáza nezrkadlí každý tick |
| expedition_results | result_id UUID PK, expedition_id+profile_id unique, payload_hash, outcome, committed_at | Jeden konečný výsledok na účastníka |
| quest_progress | profile_id+quest_id PK, state, progress | Individuálny progres |
| inventory_audit/currency_ledger | event_id UUID, subject, operation_id, delta/transition, timestamp | Záznam transakcií a opráv; nie povinný plný event sourcing |

Poznámka: názvy a atribúty sú východiskové, nie hotová migrácia. Preferovať PostgreSQL 18 ako zrelú podporovanú vetvu, overiť aktuálny patch a driver; nepoužívať plávajúci tag latest. ID dynamických inštancií a udalostí generovať na dôveryhodnom serveri ako UUID, nie na klientovi; statické definície majú čitateľné trvalé ID. Čas UTC, hmotnosť v gramoch, mena v celých jednotkách. Stavové atribúty typu JSONB validovať proti typu a verzii; transakčne významné polia (vlastník, stav, množstvo, cena, lokácia) ukladať ako relačné stĺpce.

### 7.2.2 Katalóg predmetov a inventár
- Schválený jeden kanonický verzovaný JSON katalóg v monorepe (napr. contracts/catalog/), z ktorého sa importuje serverový katalóg a generujú/validujú Unity definície. Unity ScriptableObjects odkazujú na stabilné ID a obsahujú klientsku prezentáciu (model, animácie, ikony); pravidlá a ceny nesmú byť nezávisle ručne duplikované v Java a C#. Pri zmene katalógu staré expedície dokončia beh s pripnutou verziou; migrácie starých inštancií sú explicitné. Citlivé tabuľky drop rate zostávajú iba na serveri.
- Kontajnery rozlišujú mriežku, pomenované sloty, nástavce zbrane a obsah zásobníka. Grid pozícia a rotácia; transakčne overiť celú plochu predmetu, povolené rozmery, typy slotov a zákaz cyklov. Stav kapacity je serverový; hráč pošle iba zámer presunu.
- Rozdelenie stacku vytvára nové serverové ID, zlučovanie ruší zdrojovú inštanciu alebo znižuje jej množstvo; zachovať súčet množstiev a kompatibilitu typu a stavu. Zmeny kontrolovať v transakcii. Vkladanie do chráneného kontajnera počas expedície riadi autorizovaná politika predmetov; presné pravidlá GDD otvorené.
- Jedna logická držba, žiadna súčasná položka v sklade i v expedícii. Pre MVP navrhnúť snapshot aktuálneho stavu + transakčný audit hodnotných operácií, nie full event sourcing. Transakcie zahŕňajú zamknuté dotknuté riadky kontajnerov, wallet či inštancií v konzistentnom poradí alebo optimistic locking s retry po konflikte; unikátne obmedzenia a CHECK; bežná unikátnosť anchor pozície sama nezabráni presahu viacbunkových predmetov. Konflikty testovať súbežnými požiadavkami.

### 7.3 Životný cyklus výbavy a expedície
1. Lobby: backend potvrdí nákup, predaj a zmeny loadoutu v DB transakcii.
2. Vstup: atomicky vytvoriť rezerváciu výbavy, priradiť ju účastníkovi/expedícii a zabrániť ďalšiemu použitiu v sklade či paralelnej expedícii. Game server načíta autorizovaný snapshot. Po úspešnom sprevádzkovaní relácie sa stav zmení na aktívny; neúspešný štart riadene uvoľní rezerváciu.
3. Počas expedície: game server spravuje vlastníctvo predmetov, loot, spotrebu a smrti. Novo získané inštancie ešte nie sú hráčovým lobby majetkom.
4. Výsledok: game server odošle jedinečný výsledok s ID účastníka/relácie a autoritatívnym stavom. Backend overí serverovú identitu, stav relácie a konzistenciu záznamov, atómovo uloží oprávnené výnosy, straty, úlohy a zmenu rezervácie. Opakované doručenie rovnakého výsledku vráti existujúci výsledok bez duplikácií. Kolidujúci výsledok odmietnuť a zaznamenať.
5. Smrť: zachovať iba oprávnený obsah chráneného kontajnera; stratené predmety môžu zostať na mape a prejsť na iného hráča. Zaistiť, aby sa každá inštancia pripísala najviac jednému oprávnenému výsledku bez ohľadu na poradie ukončenia expedície. Poistenie neskôr.
6. Zlyhanie siete/backendu: výsledky trvalo uchovať v dôveryhodnom retry/outbox mechanizme pred potvrdením ukončenia, opätovné doručenie idempotentne. Pád servera riešiť stavom na vysporiadanie, obmedzenými checkpointmi a explicitnou politikou obnovy; nevracať automaticky loadout pri neistom výsledku, aby nevznikli dvojité položky. Presný timeout, pravidlá reconnectu a refundácie ešte schváliť.

### 7.3.1 Navrhovaný transakčný stavový automat

- Účastník: RESERVED → ACTIVE → SETTLEMENT_PENDING → SETTLED (EXTRACTED/DEAD/TIMED_OUT), prípadne zrušená rezervácia pred štartom. Pri odpojení počas aktívnej expedície hráč nie je automaticky extrahovaný ani mu nie je vrátená výbava; presné pravidlá reconnectu zostávajú otvorené. Pád vyžaduje autorizované vysporiadanie.
- Pri vstupe v jednej transakcii uzamknúť profil a vybraný loadout vrátane vnorených predmetov, overiť že neexistuje aktívna účasť, presunúť logickú držbu všetkých inštancií do expedície a vydať join ticket až po commite. Pri neúspešnom štarte riadené zrušenie až po potvrdení, že token nemôže byť použitý.
- Game server spravuje live vlastníctvo v rámci epochy relácie. Na konci konkrétneho účastníka ho server vyradí zo simulácie, trvalo zapíše výsledok, odošle backendu a opakuje doručenie. Backend použije unique(expedition_id,profile_id) a vlastný result_id, hash payloadu, overí identitu/epochu, zamkne relevantné entity a v jednej DB transakcii zapíše výsledok, inventory zmeny, progres, audit. Odpovedá potvrdením až po commite. Rovnaké doručenie vráti rovnaký výsledok; rozporné sa odmietne. Pred potvrdením je hráčovi zobrazený stav vysporiadania.
- Výstup predmetu z expedície je možný najviac raz: jedinečná evidencia item_id a kontrola prechodu custody rezervácie/expedície na stash. Backend nikdy nevymazáva predmet len preto, že chýba v výsledku jeho pôvodného nositeľa. Ak A zomrie a B odnesie jeho predmet, výsledok A nestráca predmet globálne; pred ukončením celej relácie ostáva v držbe expedície alebo už má oprávneného nového vlastníka. Pri ukončení relácie zrušiť iba zvyšné nezískané položky po vysporiadaní všetkých výsledkov a otvorených zápisov. Vyhýbať sa kopírovaniu pri poistení; poistenie je mimo MVP.
- Navrhované checkpointy: trvalý journaling potvrdených výsledkov; periodický checkpoint vlastníctva a významných stavov (východiskovo 30–60 s, overiť overhead). Pred potvrdením extrakcie musí byť výsledok trvalo dostupný aj pri reštarte; samotný checkpoint každých 30 s nestačí. Pri strate celého serverového hosta môže byť nutná trvalá vzdialená úschova výsledkov. Fencing starého servera pred obnovou; žiadne automatické refundácie pri nejednoznačnom stave. Politikou návratu kompenzácie/finalizácie určiť v GDD/TDD a testovať.
- Navrhovaná UX politika: po potvrdenom výsledku možno ihneď späť do lobby a nezačínať ďalšiu expedíciu pri nevysporiadanom predchádzajúcom výsledku. Po technickom páde: rozlíšiť potvrdený výsledok, potvrdený neúspešný štart a nejednoznačný aktívny stav (vysporiadanie). Žiadna strata už potvrdeného lootu kvôli chybe opakovaného requestu. Konkrétne hráčske pravidlá refundácií a dĺžky reconnect okna na schválenie.

### 7.4 Minimálne testy
- Súbežný nákup pri rovnakom zostatku, presun rovnakého predmetu, paralelné požiadavky na vstup; iba jedna platná operácia podľa pravidiel.
- Prerušená transakcia, opakovaný request, neplatný ticket, nesprávny alebo neautorizovaný server; žiadna duplicitná výbava ani neoprávnený zápis.
- Kúpa → nasadenie → extrakcia → ďalšie prihlásenie; smrť a zachovanie chráneného kontajnera; loot prenesený medzi hráčmi; opakovaná finalizácia; výpadok backendu a riadené vysporiadanie.
- Migrácie DB, nezávislé vývojové/testovacie/produkčné prostredia, pravidelné zálohy s overením obnovy. Konkrétne SLA, intervaly, telemetria a retenčné pravidlá otvorené.

## 8. Architektúra Unity projektu (schválené zásady; detaily návrh)

### 8.1 Prístup a hranice modulov

- Modulárne GameObject/MonoBehaviour komponenty + čisté C# modely a služby. ECS/DOTS nie je požiadavkou MVP; zvážiť iba po profilovaní konkrétneho úzkeho hrdla.
- Herné pravidlá nezávislé od scény, UI, FishNet a HTTP, pokiaľ nepotrebujú Unity fyziku. Čisté C# modely nepoužívajú UnityEngine ani Quarkus/JPA entity. Kontrakty, katalóg a jednotky sú verziované; Java a C# implementácie pravidiel musia mať spoločné kontraktové testy.
- Assembly Definition Files (.asmdef) pre hranice závislostí, nie pre každý jednotlivý skript. Referencie smerujú jedným smerom, bez cyklov. Game.Domain a Game.Contracts bez závislosti na UnityEngine; Game.Application používa tieto moduly a deklaruje porty pre externé služby. Game.Unity.Shared obsahuje Unity fyziku, spoločné časti simulácie a mapové komponenty; Game.Networking obsahuje FishNet adaptéry. Client a Server skladajú príslušné komponenty cez porty/rozhrania, žiaden z nich nie je závislosťou Shared ani Networking.
- Schválené explicitné skladanie závislostí (composition root) a constructor injection v obyčajných C# triedach. MonoBehaviour napojiť v bootstrap/factory; VContainer nie je súčasť MVP; zvážiť iba pri preukázanej potrebe. Vyhnúť sa globálnym mutable singletonom, statickému stavu relácie a neobmedzenému globálnemu event busu. Životnosť služieb rozlišovať podľa procesu, expedície a hráča.
- Lokálny vstup a UI posielajú zámer; autoritatívny dedikovaný server overuje pohyb, interakcie, zásahy, stav inventára, AI, loot a expedíciu. Predikcia na klientovi smie zdieľať iba potrebné pravidlá simulácie, nie autoritu ani serverové tajomstvá. Synchronizované DTO a sieťové komponenty sú oddelené od perzistentných modelov.
- Kontrakty pre čas/tick, náhodnosť, persistence a externé volania tam, kde pomáhajú testovateľnosti. Gameplay udalosti scoped v rámci relácie a modulu; sieťové príkazy vždy overené. Nevytvárať všeobecný framework dopredu.

### 8.2 Navrhované assemblies a zodpovednosti

| Assembly | Zodpovednosť |
|---|---|
| Game.Contracts | Verziované C# DTO, kódy a kontrakty pre backend, nezávislé od Unity. |
| Game.Domain | Pravidlá inventára, výbavy, zdravia, survivalu a progresu vhodné pre čisté C# testy. |
| Game.Application | Use cases, rozhrania služieb, orchestrace mimo Unity prezentácie. |
| Game.Unity.Shared | Unity komponenty, fyzika, spoločný motor pohybu, hitboxy, interakcie a mapové komponenty. |
| Game.Networking | FishNet NetworkBehaviour, RPC, replikácia, predikcia, adaptéry transportu; klient/server zdieľajú kompatibilný sieťový layout. |
| Game.Client | Vstup, kamera, vizuály, zvuk, HUD, 2D lobby, inventárová prezentácia a klientsky backend adapter. |
| Game.Server | Autoritatívne systémy NPC, lootu, emitovania, extrakcie, expedície, custody a backend server adapter s odolným doručovaním výsledkov. |
| Game.Editor | Import katalógu, kontrola ID, editoračné a build nástroje; editor-only. |
| Game.Tests.* | EditMode čistých pravidiel, PlayMode komponentov, oddelené integračné testy siete a backendu. |

Client a Server majú vlastné composition roots. Networking nemá spätnú závislosť na Client/Server; použije spoločné rozhrania a server/client bindingy zapojené pri štarte. Presný počet assemblies a verejné API zjemniť pri prvom prototype.

### 8.3 Priečinky a obsah

```text
game/
  Assets/
    _Game/
      Scripts/
        Contracts/
        Domain/
        Application/
        UnityShared/
        Networking/
        Client/
        Server/
        Editor/
      Scenes/
      Prefabs/
      Content/
      Art/
      Audio/
      UI/
      Tests/
  Packages/
  ProjectSettings/
backend/
contracts/
  catalog/
  api/
infrastructure/
docs/
```

Vnútri assemblies organizovať skripty podľa funkcie (Inventory, Combat, Survival, Movement, Expeditions, Anomalies, Communication, NPC). ScriptableObjects pre statickú prezentačnú konfiguráciu s odkazom na stabilné item ID, nie live stav hráča. Zdroj statických herných definícií ostáva spoločný JSON katalóg; server-only drop tabuľky nenahrávať do klienta. Zdieľané kontrakty a katalóg validovať v CI.

### 8.4 Scény, prefaby a buildy

- ClientBootstrap: inicializácia vstupu, prezentácie, backend klienta, FishNet a konfigurácie. Lobby: 2D UI. Expedition_City: spoločná scéna Zabudnuté mesto s kolíziami, spawnmi a extrakčnými miestami. Schválená jedna greybox mapová scéna pre MVP; prípadné rozdelenie povrchu a metra do aditívnych scén až neskôr po profilovaní. FishNet scene management a kompatibilitu spawnov overiť prototypom.
- ServerBootstrap: dedikovaný Linux server bez používateľského rozhrania, s rovnakou verziou mapových dát, fyziky a sieťových prefabov ako klient. Odstrániť čisto prezentačné komponenty/assety tam, kde to build pipeline umožní; overiť Unity Dedicated Server build. Server-only citlivú implementáciu a konfiguráciu nezahŕňať do klienta. Použiť oddelené build profily, vhodné assembly/define constraints vrátane UNITY_SERVER podľa potreby; neodstraňovať selektívne zdieľané NetworkBehaviour alebo meniť poradie serializovaných komponentov, ktoré sieť potrebuje na oboch stranách.
- Player prefab: sieťová identita, motor, kolízne/hitbox komponenty a replikovaný stav; lokálny vstup/kamera a HUD len pre vlastníka na klientovi; iba server rozhoduje o výsledkoch herných operácií. Weapon prefab oddeľuje herný stav a vizuálny model/animácie. Modul NPC server rozhoduje o zámere a správaní, klient zobrazuje replikovaný stav.
- Navrhované: Unity Input System; NavMesh/AI Navigation pre prvé NPC (serverová navigácia); schválené uGUI ako jednotný UI systém MVP pre HUD a komplexný drag-and-drop inventár. Otestovať mriežku, drag-and-drop, škálovanie pri 720p a 1080p. Nemiešať UI frameworky bez konkrétneho dôvodu. Verzie prídavných balíkov zatiaľ neurčené.

### 8.5 Prvé architektonické overenie

- Dva samostatné klientské procesy a samostatný Linux server v greybox scéne; pripojenie, synchronizácia a pohyb, serverový spawn, klientsky HUD a oddelené buildy. Testovať aj klienta na Windows.
- EditMode: grid kolízie, stackovanie, kontajnery, poškodenie a výpočty staminy; PlayMode: pohyb, interakcie, prefaby a načítanie scén; integračné testy: autorita, odpojenie, reconnect, zmena inventára, API kontrakty, expedičné výsledky. Testovací plán rozšíriť podľa implementovaných mechaník.
- Overiť profilerom CPU, RAM, GC, sieť a frame time na cieľových zariadeniach pred optimalizáciami. Tick rate 30 Hz a FPS sú odlišné merania. Nie je zatiaľ implementované ani zmerané.
- Schválené: GameObject + čisté C#, manuálna DI, uGUI, jedna mapová scéna v MVP. Ostatné implementačné detaily sa môžu upraviť po prototype.

## 9. Hlasová a textová komunikácia (schválené zásady; detaily návrh)

### 9.1 Rozsah, voľba technológie
- Podľa GDD MVP obsahuje lokálny textový chat, proximity voice a rádiový voice chat. Nie globálny expedičný ani bezpodmienečný tímový kanál. Hlasové pakety nesmú obchádzať pravidlá vybavenia, frekvencie, života hráča a expedície.
- Schválená architektúra: vlastná tenká integračná vrstva nad existujúcim Opus kodekom (nie vlastný kodek), FishNet unreliable transportom a autoritatívnym serverovým routingom. Nezávislosť od externého voice providera a Steam distribúcie. Vyžaduje implementáciu mikrofónu, resamplingu, playbacku, jitter buffera, prípadného DSP, zlyhaní zariadení a ochrany pred zneužitím. Overiť konkrétnu udržiavanú Opus knižnicu (napr. libopus wrapper alebo C# Concentus), licenciu, Linux/Windows ABI, Unity Mono/IL2CPP a výkon. Verzie zatiaľ neurčené.
- Alternatíva Dissonance: hotová hlasová vrstva, Windows/Linux, room/positional/direct funkcie, platený asset; FishNet integrácia komunitná. Overiť serverový prístup k routingu, nepovoliť P2P cestu obchádzajúcu server, spoofing identity ani neoprávnené rooms. Klientsky prístupový token či lokálne mute nestačí. Integráciu kúpiť až po schválení.
- Alternatíva Vivox: spravovaná služba s 3D a skupinovými kanálmi; Windows/Linux. Vlastné bezpečné tokeny z dôveryhodného backendu, server-side kick/mute; expirácia join tokenu sama neukončuje existujúce členstvo. Overiť vynútiteľnosť polohy, rádiového dosahu, rýchlej revokácie a oddelenia expedičného/lobby audio. Závislosť od služby, cien a dostupnosti.
- Alternatíva Steam Voice: pracuje so zachytením, kompresiou a dekompresiou hlasu, transport a pravidlá sa doplnia vo FishNet; zvažovať až pri výbere Steam distribúcie.
- Schválené Opus + FishNet, samostatné lokálne a rádiové PTT, lokálny hlas do 25 m, dynamický rádiový dosah podľa rádia a prostredia, priestorový hlas a tlmenie prekážkami, odpočúvanie, rušenie, infekcia, lokálny text, rádiové DSP, batérie a spotreba, zákaz komunikácie so živými po smrti/extrakcii, reakcie NPC na hlas a lokálna počuteľnosť rádiového hovoru. Žiadna technológia nebola ešte implementovaná ani testovaná. Ostatné alternatívy sú iba rezervné možnosti, konkrétne technické parametre ostávajú návrhom.

### 9.2 Autorita, sieť a zvuk
- Mikrofón -> klientský capture/encoder -> autentifikovaný kanál FishNet -> server vyhodnotí oprávnených príjemcov -> len týmto klientom relay komprimovaný payload -> decoder / jitter buffer / AudioSource / AudioMixer. Audio sa nepoužíva na serveri pre analýzu slov a nedekóduje sa pri bežnom routingu. Quarkus nesprostredkúva voice payload ani ho nezapisuje do DB.
- Proximity: stlačenie samostatného PTT, príjem hráčmi v rovnakej expedícii podľa autoritatívnej 3D polohy; schválený max dosah 25 m, navrhovaný text 25 m. Zoslabovanie so vzdialenosťou, zvuk zo zdroja, hrubá occlusion podľa stien/podlahy a akustických zón; oddeliť povrch a metro aj keď sú geometricky blízko. Server nemá posielať hlas hráčovi mimo povoleného dosahu; lokálne DSP je iba prezentácia, nie bezpečnostná hranica.
- Radio: samostatný PTT, iba funkčné zapnuté zariadenie (vlastnené/vybavené podľa schválených pravidiel), rovnako naladený vysielač a prijímač, platná relácia, oprávnený životný stav. Schválený dynamický dosah podľa typu zariadenia, prostredia a rušenia; 300 m na povrchu iba navrhovaná referenčná hodnota pre prvé rádio. V MVP digitálne ID fiktívnych frekvencií (integer) namiesto float; nie skutočný RF signál. Dosah a stav server-authoritative, členstvo vo frekvencii sa neodvíja od členstva v tíme; cudzí hráč môže naladiť rovnakú frekvenciu. Po infikovaní, vypnutí, vybití, strate zariadenia, smrti/extrakcii či zmene frekvencie okamžite ukončiť nové doručovanie; prijímače zahodia zastarané frame pre starú generáciu kanála pri aplikovaní zmeny. Žiadny automatický tímový fallback. Znovuzískanie oprávnenia vyžaduje aktuálne serverové overenie.
- Schválené: reč hráča pri rádiovom PTT je počuteľná aj v jeho lokálnom okolí. Navrhovaná implementácia: enkódovať jeden stream, server určí zjednotenie lokálnych a rádiových príjemcov, každý dostane jeden frame s povoleným režimom playbacku; pri súbehu oboch dosahov prednostne lokálny 3D hlas, bez dvojitého prehratia. Pri nefunkčnom rádiu umožniť lokálnu reč len s jasnou signalizáciou zlyhania rádia; presný UX ešte testovať. Dve PTT tlačidlá, prednosť rádiového pri súbehu. Rádio v klientskom AudioMixer 2D s bandpass/šumom/praskaním a redukciou kvality podľa signálu; zachovať zrozumiteľnosť. Akčná odozva na zmenu stavu nesmie závisieť len od zvukového efektu.
- In-game hack stanice je fiktívna autorizovaná herná interakcia. Server zviditeľní len povolený výber aktívnych fiktívnych frekvencií v expedícii, nie nahrávky, reálne údaje ani celý interný zoznam poslucháčov. AI infekcia vyhodnotená modulom Electronics na serveri; zmena stavu vypne rádio, PDA/HUD podľa pravidiel, klasická mapa/kompas a proximity ostávajú dostupné. Úspech, intervaly a riziká budú vybalansované.
- Schválené: NPC reagujú na hlas aj pri rádiovom PTT z lokálneho zdroja reči. Návrh: server pri oprávnenom aktívnom stream-e generuje časovo obmedzený noise event s konfigurovanou hernou intenzitou, aj ak nie sú v okolí ľudskí príjemcovia; bez rozpoznávania obsahu alebo dekódovania hlasu. Batérie a energia sú stav itemu; server spotrebu počíta pri zapnutí/prenose podľa konfigurácie a uloží významný stav cez inventár. Detail spotreby a akustické správanie NPC ostávajú návrhom.

### 9.3 Technické parametre (východiskové hodnoty na meranie)
| Parameter | Návrh |
|---|---|
| Kodek | Opus, mono, existujúca knižnica |
| Sample rate | 48 kHz alebo 24 kHz podľa CPU/drivera |
| Frame | 20 ms, 50 frame/s počas reči |
| Priemerný cieľový bitrate | 16–24 kbit/s na hovoriaceho pri aktívnej reči |
| Prenos audio | Unreliable, bez retransmisie starých frame; sequence, stream generation, timeout, limity MTU |
| Zmeny stavu a príkazy | Reliable, autorizácia a verzia stavu; audio až po overení stavu |
| Jitter buffer | adaptívne, počiatočne 60 ms; otestovať ~40–100 ms |
| Lokálny hlas a text | 25 m, 3D dosah; akustické zóny |
| Rádio | Dynamický dosah schválený; 300 m iba navrhovaná referenčná hodnota, podľa typu a prostredia |
| Cieľová latencia hlasu | p95 <= 200 ms end-to-end pri reprezentatívnej sieti; overiť |
- Pri teoretických 12 súčasne hovoriacich, 11 prijímateľoch a 24 kbit/s = 132 smerovaných streamov, payload 3,168 Mbit/s od servera + 0,288 Mbit/s vstup; bez hlavičiek, šifrovania, hernej prevádzky a prípadnej duplikácie kanálov. Routovanie iba oprávneným príjemcom výrazne znižuje reálnu záťaž; testovať aj extrém. Hlas oddeliť od ticku simulácie a obmedziť enqueue, kusy a rozpočet; FishNet batching/tick môže pridať latenciu, zmery.
- Model komponentov (návrh): IVoiceCapture/IVoiceCodec/IVoicePlayback v Client, IVoiceTransport / VoiceFrame v Networking, VoiceRoutingService/RadioService/LocalTextChatService v Server; akustika prezentácie v Client. Storage len serverom potvrdený item stav (ak významný) a preferencie hráča, nie zvuk. Explicitné DI a testovanie eligibility bez mikrofónu.

### 9.4 Ochrana, UX a testovanie
- Identita odosielateľa zo serverom autentifikovanej relácie, nie z payloadu. Limity veľkosti, frekvencie packetov, sequence, pamäte a fronty na hráča a expedíciu. Kontrola prijímateľov pri každom doručení, žiadna globálna distribúcia s klientským mute. Bezpečné šifrovanie a integritu transportu overiť osobitne (unreliable neznamená encrypted; FishNet samotný nie je záruka). Neposielať voice, ak relácia nie je oprávnená. Nevytvárať vlastnú kryptografiu.
- Reconnect, opustenie expedície a smrť ukončia streamy; po pripojení nové autorizované streamy. V lobby prípadný party voice neskôr; v expedícii žiadny systémový party kanál mimo pravidiel rádia. Schválené: mŕtvi/extrahovaní hráči nekomunikujú so živými cez herný chat.
- Text: server overí vzdialenosť a stav, filter dĺžky a rate limit, escape všetkého používateľského textu (vrátane rich-text), doručenie reliable len oprávneným klientom. Žiadne hlasové nahrávanie ani prepis v MVP. Mute hráča, hlasitosť hlasu/radia, vypnutie mikrofónu, výber zariadenia, nastaviteľné PTT, oznámenie prenosu (aj bez elektronického HUD), test mikrofónu, lokálny block a report na zneužitie. Minimalizovať metadáta, bez hlasového obsahu v logu a bez automatického záznamu. Retenčná a moderátorská politika pred verejným testom.
- Hráči môžu používať externý Discord, nemožno spoľahlivo vynútiť zákaz externej komunikácie; in-game mechaniky neposkytujú mimohernej komunikácii bonusy.
- Testy 2 potom 4–6 a 12 klientov na Linux/Windows vrátane zmeny frekvencie uprostred prenosu, odobratia rádio-itemu, infekcie, povrch/metro, odpojenia, smrti, mutovania, oneskorených frame, podvrhnutého adresáta a nesprávnej expedície, spam/packet loss, latency/CPU/GC. Overiť aj hotplug headsetu, vypnutie PTT pri strate focusu, nastavenia mikrofónu, crash bezpečne uzavrie stream. Bez úspešnej validácie neoznačiť hlasový subsystém za hotový.

## 10. Sieťová simulácia, predikcia a balistika (schválené zásady; detaily návrh)

### 10.1 Čas a rozpočet simulácie
- Schválený 30 Hz serverový tick (33,33 ms), neskôr porovnanie s 60 Hz (16,67 ms). Fixed tick nezávislý od render FPS; lokálny pohľad a grafika v Update/LateUpdate, vstupy zachytiť každý frame a zhromaždiť do tick command. Jednorazové impulzy (skok, výstrel) majú sekvenciu, nesmú zmiznúť medzi frame/tick ani sa pri replay zopakovať ako vedľajší účinok.
- FishNet TimeManager ako zdroj tick time a riadenie fyziky pri predikcii; žiadna duplicitná Physics.Simulate/FixedUpdate simulácia. Schválené CharacterController + vlastná C# logika a samostatný stav pohybu; server a klient používajú rovnaký motor a tick delta. Rigidbody predikcia pre dynamické interakcie až podľa potreby, nie povinná pre hráča. Unity PhysX nie je garantovane bitovo deterministický naprieč Windows/Linux; autoritatívny reconcile je nutný.
- Predbežný cieľ p95 serverovej práce na tick <= 20 ms pri 30 Hz na reprezentatívnej scéne (nie celý tick interval), track p99 a backlog, bez dlhodobého preťaženia; 60 Hz vyžaduje nový rozpočet. Meranie bez grafiky, počas PvPvE, zvuku, emisií a inventáru. Nezvyšovať tick rate bez merania.

### 10.2 Pohyb a replikácia
- Klient posiela InputCommand s tick/sequence, normalizovanými osami, yaw/pitch, bitmi pohybu a sekvenciami jednorazových akcií. Identita z autentifikovaného pripojenia. Klient neposiela dôveryhodnú polohu, rýchlosť ani staminu. Server overí konečnosť hodnôt, bounds, tick window, sekvenciu, povolené stavy a autoritatívne limity hmotnosti, zranení, staminy, kolízií. Žiadne extra pohybové kroky podľa počtu packetov. Pri krátkom výpadku len bezpečne limitovaná náhrada posledného vstupu; po limite neutrálny vstup; žiadne opakované one-shot akcie.
- Client-side prediction vlastníka: lokálne okamžite simulovať, uložiť vstup a stav do ohraničenej histórie. FishNet Replicate/Reconcile API a tick synchronizácia; server simuluje rovnaký vstup, vráti autoritatívny stav k ticku (poloha, rýchlosť, rotácia, stance/collider, grounded, stamina a relevantné modifikátory). Klient obnoví tento stav, odstráni potvrdené vstupy a prehrá novšie. Žiadne replay poškodenia, zvuku, spotreby itemu ani externých API. Vizualizáciu drobnej korekcie vyhladiť na graphics child; kolízny stav korigovať okamžite. Veľká korekcia/teleport resetuje históriu a smoothing.
- Serverový stav vzdialených hráčov a NPC interpolovať (schválený počiatočný buffer 2 ticky, 66,7 ms pri 30 Hz); vlastný pohyb nepodrobiť vzdialenému interp bufferu. Menšia extrapolácia len po testoch, časovo limitovaná; pri dlhom výpadku zastaviť vizuálne predikovanie. Interpolation PredictionManager a graphic smoothing majú rozdielne úlohy, nezdvojiť ich bez merania. Nezapínať client-authoritative NetworkTransform súbežne s predikciou vlastníka. Pre jednoduché serverom riadené objekty použiť server-authoritative NetworkTransform alebo vlastný snapshot podľa potreby.
- Predbežná história 32–64 tickov pre vstupy/reconcile, separátna hitbox história 0,5 s na diagnostiku a povolený rewind; história nie je povolenie spätnej akcie až do jej plnej dĺžky. Tick ring buffer, wrap-safe porovnania. Snapshot/authoritative reconcile štart najviac raz za tick, neskôr adaptívne znížiť podľa merania; NPC vizuály 10–15 Hz východiskovo, autoritatívne kolízne/pohybové stavy po ticku.

### 10.3 Projektilová balistika a lag compensation
- GDD vyžaduje projektily s dobou letu; žiadne klientom potvrdené zásahy, ani plošný hitscan ako náhrada. Klient pošle zámer streľby (sekvencia, tick, smer pohľadu), lokálne predikuje animáciu, zvuk a tracer; server overí oprávnenie, stav zbrane a munície, kadenciu, deduplikuje shot ID, stanoví autoritatívny pôvod a smer podľa herného stavu a vytvorí projektil. Lokálny vizuál nie je potvrdený damage. Spotreba a poškodenie iba raz, na serveri, jednoznačná identita výstrelu; neúspešný výstrel opraví klientsku prezentáciu.
- Projektily v serverovej dátovej simulácii, nie jeden NetworkObject per bullet ani každý tick prenášaný transform. Pohyb integruje hernú gravitáciu a neskôr odpor/penetráciu podľa item definície a schváleného GDD. Kontrola kolízie po úsekoch medzi predchádzajúcou a novou polohou (sweep/segment cast), v prípade potreby substeps; neznamená hitscan celej trajektórie. Server rozhoduje o zasiahnutej časti tela, ochrane, poškodení, penetrácii a konci letu podľa herných pravidiel. Replikovať identitu/počiatočný stav a relevantné efektové udalosti, vizuálne projektily klient interpoluje/simuluje. Základ MVP najskôr len jeden jednoduchý typ zbrane a typ projektilu. Schválený object pooling klientskych projektilových efektov; server používa kompaktné dátové štruktúry.
- Schválená postupná implementácia lag compensation: (A) základ bez historického zásahu, server spúšťa skutočný projektil a klient lokálny vizuál; (B) obmedzený serverový catch-up pre oneskorený výstrel, prepočet po malých časových úsekoch od serverom validovaného času výstrelu do prítomnosti, potom normálna simulácia. Historická poloha strelca, hitboxy a dynamické prekážky musia zodpovedať času každého úseku (alebo konzervatívny fallback bez rewindu, ak história chýba). Neprepínať celý svet do jedného starého ticku a nerozhodovať o zásahu na základe budúcej polohy cieľa. Žiadne instantné posunutie projektilu cez stenu. Porovnať baseline a historický prístup pri rôznych RTT. Ak starý stav cieľa či prekážky nemožno obnoviť bezpečne, nepoužiť zvýhodňujúci catch-up.
- Schválený počiatočný limit kompenzácie 150 ms celkového historického okna, nie automatické pridanie ping/2 + libovolný klientsky offset; server odvodí prípustné stáří z časovej synchronizácie, RTT, známeho interp bufferu, monotónnych tickov a limitu. Staré/budúce/replayed požiadavky odmietnuť alebo bezpečne spracovať bez chrono výhody. Výsledky neupravujú už potvrdenú smrť, spotrebu či inventár spätne. Spracovanie súbežných výstrelov a trade kill pravidlá dopracovať explicitne; nie klientské tvrdenie o starom zásahu.
- FishNet Pro Raycast/ColliderRollback je voliteľný pre okamžité raycast mechaniky a prípadnú budúcu historickú kolíznu integráciu; oficiálna dokumentácia odlišuje over-time projectiles. Nevyžaduje nákup v prototypovej fáze. Samotný Pro rollback nerieši automaticky časovo korektný let projektilu. Schválené FishNet Free a úzko zameraný prototyp. O Pro rozhodnúť podľa testov, licencie a prínosu.

### 10.4 Prenos, relevancia a integrita
| Stav | Frekvencia / spôsob (návrh) |
|---|---|
| Input, poloha a reconcile | 30 Hz, predikcia, sekvencie, unreliability s redundanciou podľa FishNet |
| Vzdialený hráč | 30 Hz max, zmenový snapshot/interpolácia |
| NPC vizuálny stav | 10–15 Hz podľa relevancie |
| Survival stav | zmeny stavu a 1–2 Hz pre pomalé hodnoty; dôležité poškodenie okamžite |
| Výstrel / akcia | časovo citlivý zámer, deduplikácia, obmedzený retry; výsledok a trvalý stav spoľahlivo |
| Inventár a interakcie | reliable príkaz+výsledok, version/operation ID, server overuje dosah a držbu |
| Smrť, lifecycle, emisie, extrakcia | spoľahlivé potvrdené udalosti a aktuálny stav pre reconnect |
| Hlas | oddelený rozpočet podľa kap. 9 |
- Reliable nezaručuje idempotenciu aplikačných operácií; stav a výsledok sa dá rekonštruovať po reconnecte. Unreliable iba pre stav, ktorý môže nahradiť novšia správa, alebo riadenú redundantnú sekvenciu; lifecycle udalosti a výstrel/spotreba nesmú potichu zaniknúť. V prototypovej fáze príkaz jednorazového výstrelu reliable s vlastným shot ID a kontrolou stáří, neskôr alternatíva redundantného command streamu po teste.
- FishNet Observer System pre interest management: zdieľané informácie len relevantným účastníkom relácie; schválená kombinácia vzdialenosti a zón podľa typu entity, konzervatívny prefetch/hysterézia proti pop-in pri výhľade, žiadny slepý hard cut hráčov na krátku vzdialenosť. Viditeľnosť v hre nie je rovnaká ako observer: chrániť citlivé údaje (skrytý loot, presná výbava, súkromné zdravie a úlohy) aj pred upraveným klientom. Server rozhoduje o relevantnosti, nevychádzať z klientskych požiadaviek na ľubovoľné entity. Predikcia/interpolácia neospravedlňuje povolenie klientského input spoofingu.
- Na vzdialených entitách neposielať celé JSON inventára; kompaktne serializované tick dáta, bitmasky, podľa merania kvantizácia. Server-only tabuľky dropov a stav NPC rozhodovania ostávajú lokálne. Klient len stav potrebný pre prezentáciu. Protokol verzovaný, nekompatibilný build nepripojiť.

### 10.5 Overenie a parametre na schválenie
- Matica RTT 0/50/100/150/200 ms, jitter 0/10/30 ms, packet loss 0/1/3/5 %, burst loss, asymetria, 2/4–6/12 klientov. Linux server + Windows a Linux klient; dedikovaný server, nie len host.
- Testy: pohyb po schodoch, zmena collider stance, kolízia, stamina pri replay, neplatný input, duplicita/retiming výstrelu, zásah pri pohybe cieľa, pohyb dverí, oneskorený paket, projektilový tunneling, trade a smrť, strata snapshotu, súbežný loot a hlas + combat. Merať p50/p95/p99 tick time, počet a veľkosť korekcií, hit disagreement, latency, throughput, GC a pending queues. Po baseline nastaviť kvantitatívne kritériá; žiadne tvrdenie o dosiahnutom výkone.
- Schválené: CharacterController + vlastná C# logika, client-side prediction, server reconciliation, interpolácia vzdialených hráčov a NPC (2 ticky), autoritatívna projektilová balistika, predikcia vizuálnych efektov streľby, história hitboxov, postupná kompenzácia latencie projektilov (limit 150 ms), FishNet Free s možnosťou Pro po testoch, interest management vzdialenosť + zóny, serverová validácia vstupov, pooling projektilových efektov. Presné implementačné a výkonnostné parametre ostávajú východiskové; neboli merané.

## 11. Autentifikácia, autorizácia a anti-cheat (schválené zásady; detaily návrh)

### 11.1 Identita hráča a backend
- Hra má jeden interný UUID account a jeden profil na účet v MVP. Externú identitu uložiť ako jedinečný pár (issuer/provider, subject); oddeliť ju od display name, emailu a profile ID. Nikdy automaticky nezlučovať účty podľa emailu. Prepojenie inej identity iba po autentifikácii oboch a jednoznačnom súhlase; pre MVP nemusí byť implementované.
- Schválené Steam Authentication a Steamworks integrácia od začiatku; hráči sa neprihlasujú cez samostatný Keycloak účet. Unity používa Steamworks SDK cez overený C# wrapper (kandidát Steamworks.NET, iný wrapper podľa testu). AppID, Steamworks partner účet, SDK verzia, licencia a entitlement test ešte neoverené; získanie vlastného AppID je podmienka end-to-end overenia produkčnej autentifikácie. Testovací adapter len v izolovaných dev/test buildoch, nikdy v produkcii.
- Steam klient vyžiada GetAuthTicketForWebApi s očakávaným identity parametrom, počká na callback, odošle ticket cez HTTPS na Quarkus. Backend použije ISteamUserAuth/AuthenticateUserTicket so správnym AppID a Publisher Web API key; overí výsledok a príslušné ownership/entitlement podmienky cez Steam API. Nikdy nedôveruje SteamID z klienta. SteamID64 ukladať ako string alebo presný číselný typ bez straty presnosti, mapovať jedinečne na interný účet. Publisher key len v backend secrets, nie v Unity. Nezapisovať ticket ani kľúč do logov, vrátane outbound HTTP URL/query logov. Overiť pravidlá životnosti/cancel ticketu podľa SDK, replay a revokáciu. Steam výpadok: nové produkčné login odmietnuť bezpečne, nie nahradiť mockom; už prihlásené relácie len podľa schválenej serverovej politiky.
- Navrhovaný model hernej backend relácie: po úspešnej Steam verifikácii Quarkus vydá krátkodobý kryptograficky náhodný opaque session/access token (štart 10 min, obnoviť s novým Steam ticketom; dlhšia relácia/refresh neskôr ak potrebné). Ukladať iba hash tokenu, account_id, expiry, revoked_at, session generation; klient drží token v pamäti. Overovať na HTTPS REST cez štandardný serverový auth mechanizmus, revokovať pri logout/bane; bezpečná rotácia a limit súbehu. Žiadne vlastné spracovanie hesiel ani vlastná kryptografia. Alternatíva overený token-exchange/authorization server ak neskôr potrebujeme JWT; Steam ticket nie je OIDC JWT. Session token sa nepoužíva na game transport ani pre interné API.
- Schválený OAuth2 Client Credentials pre game servery; samostatný autorizačný server (navrhovaný Keycloak iba pre service accounts a prípadne administrátorov, nie login hráča). OIDC bearer overenie v Quarkuse pre služobné tokeny, oddelený issuer/audience/scopes a auth mechanizmus pre player sessions; admin identity samostatné, MFA povinné. Keycloak ako konkrétny poskytovateľ zatiaľ návrh. Oddelené realm/DB role a dev/test/prod credentials; produkčný secure režim. Quarkus overuje podpis, issuer, audience, platnosť a scope pri service tokenoch. Všetky endpointy default deny a objektová autorizácia; parameter binding, DTO validácia, limity, bez citlivých logov. Oddelené Public/Internal/Admin API.

### 11.2 Vstup na dedikovaný server, spojenie a reconnect
Schválené jednorazové join a samostatné reconnect tickety; šifrovaná komunikácia pred verejným testovaním. Presné expirácie a transport ostávajú návrhom.
1. Hráč autorizovaný v lobby požiada o expedíciu. Backend kontroluje account status, odomknutie mapy, aktívne relácie, členov skupiny a atomicky rezervuje loadout (kap. 7).
2. Backend pridelí overený game server, expedition_id, participant_id, server_id a epoch; až po commite vráti endpoint, verziu protokolu a krátkodobý, jednorazový, náhodný opaque join ticket. Navrhovaná platnosť 60 s; uložiť len hash ticketu a metadata/expiry. Vydanie nového ticketu zneplatní starý, ak nebol použitý; rezervácie sa pri expirácii nerušia bez koordinácie stavu.
3. FishNet custom Authenticator pred spawnom a replikáciou overí ticket cez interné backend API z autorizovaného servera (atomické redeem na účastníka, server/epoch, stav rezervácie, platnosť a account ban). Iba úspešné redeem umožní asociáciu NetworkConnection s profile ID. Žiadny account/profile ID z klienta nie je autoritatívny. Rate limit a timeout predautentifikačného handshake; žiadne gameplay správy z neautentifikovaných spojení.
4. Výpadok počas redeem: backend má idempotentné potvrdenie viazané na server epoch a konkrétny join attempt; server môže bezpečne retry bez druhého spawn. Nové spojenie potrebuje nové oprávnenie; neakceptovať reuse ticketu na iný connection. Súbežný redeem, expirácia, zmena epochy a opakovaný ticket musia byť testované.
5. Oddelený reconnect ticket po novom overení backendom a platnom stave účasti; nový connection epoch nahradí predchádzajúci, bez duplikácie postavy alebo loadoutu. Presná dĺžka reconnect okna, správanie tela po odpojení a politika kompenzácie pádu ešte otvorené.
- Join ticket posielať iba cez autentifikovaný šifrovaný kanál s overením identity prideleného servera, nikdy nie lobby access/refresh token cez raw UDP. FishNet Authenticator sám nie je šifrovanie. FishNet Tugboat pre lokálny izolovaný prototyp; pred verejným testom vybrať a prakticky overiť kompatibilný bezpečný transport so zavedenou kryptografickou knižnicou/protokolom (napr. vhodná implementácia DTLS alebo bezpečný transport/adaptér podporujúci reliable/unreliable). Požiadavky: server authentication, confidentiality/integrity a replay ochrana, MTU, latency, Linux/Windows, bezpečné overenie kľúčov; žiadna vlastná kryptografia. Ak chýba overený transport, verejný test blokovaný. Izolované LAN testy iba s jednorazovými dev povereniami a bez reálnych údajov.

### 11.3 Herný server a interná infraštruktúra
- Oddelená služobná identita game servera: schválené OAuth2 client credentials (Keycloak service account je kandidát) cez TLS, jedinečné poverenia per host/inštancia podľa orchestrácie, krátkodobé service access tokeny s oddeleným audience a minimálnym scope. Backend overuje priradenie servera k expedition_id a epoch aj po autentifikácii; starý server nesmie finalizovať reláciu. Alternatíva mTLS per server, prípadne doplniť k OAuth neskôr. Žiadny zdieľaný univerzálny admin kľúč. Bootstrap credentials mimo klienta, kontajnerového image a Git; obmedziť prístup, rotácia a revokácia.
- Interné endpointy prístupné len z privátnej siete/reverse proxy pravidiel; PostgreSQL a admin porty nezverejňovať na internet. TLS medzi dôveryhodnými komponentmi, bezpečné secrets cez runtime secret mounts/provisioning, lokálne .env mimo Git s bezpečnými oprávneniami, .env.example bez reálnych hodnôt. Oddelené dev/test/prod prostredia. Produkčný game server nemá priamy DB prístup; audit rezervácie, finalizácie, výsledkov a admin zásahov cez backend. Least privilege DB role, samostatná migračná rola.
- Backend nevykonáva herné požiadavky na základe klientskych výsledkov. Fencing a transactional outbox podľa kap. 7. Kontrola version/epoch, idempotency, limity, ochrana proti súbehu. Incident response: vypnúť dotknuté expedície, revokovať poverenie servera, izolovať dáta a obnoviť z overených záloh; korekcie ekonomiky explicitné, auditované.
- Firewall, oddelenie verejných a interných portov, reverse proxy HTTPS s obnovou certifikátov, kontrola hosta a závislostí, limity pripojení/packetov, monitorovanie a DDoS ochrana podľa VPS poskytovateľa. Bez garancie ochrany pred volumetrickým DDoS na bežnom VPS.

### 11.4 Anti-cheat, detekcia a sankcie
Schválené serverová validácia všetkých operácií, audit inventára a ekonomiky, detekcia podozrivého správania, reporty, dočasné a trvalé bany, manuálne posudzovanie. Schválené oddelené API a prostredia a MFA administrátorov (kap. 11.1–11.3).
- MVP: server-side validation ako primárna prevencia, nie vlastný kernel driver. Kontrola pohybových limitov/kolízií, kadencie/stavu zbrane a zásahu, serverový loot, reálne vlastníctvo a dosah interakcie, chránený kontajner, ekonomické invariants, anti-replay, interest management, hlasový routing. Klient môže byť modifikovaný aj pri IL2CPP; build hash/version je kompatibilita, nie dôkaz integrity. Nepoužívať obfuskáciu ako bezpečnostnú hranicu.
- Server odmietne neplatný príkaz, opraví stav, zaznamená dôvod kategórie a podľa frekvencie obmedzí zdroj. Telemetria podozrivých prejavov (neplatný vstup, neobvyklé štatistiky, nekonzistentné ekonomické operácie) pre manuálne posúdenie; ping/jitter/bug ani jeden štatistický signál nie sú dôkaz cheatingu. Neuchovávať audio, nezhromažďovať obsah nesúvisiaci s hrou ani invazívne OS skeny. Dátové minimá, prístupové roly, redakcia tokenov/IP podľa potreby, retencia ešte navrhnutá pred publikovaním.
- Automatické odmietnutie neplatnej operácie, dočasné rate-limit/kick pri preukázanom protokolovom zneužití; permanentný ban až po dôveryhodnom dôkaze a ľudskej kontrole, záznam dôvodu, moderátor a odvolanie. Account status (ACTIVE/SUSPENDED/BANNED), ban record s scope, reason_code, start/end, reviewer; server znovu overuje pri join/reconnect, aktívna relácia potrebuje revokáciu a definované vysporiadanie výbavy bez duplicít. Sankcie a majetkové dôsledky dopracovať pred verejným testom. Report hráča z hry; žiadne verejné automatické obvinenia.
- Schválené iba serverové anti-cheat riešenie, bez integrácie externého anti-cheatu aj bez klientského kernel drivera. Serverová validácia nedokáže spoľahlivo odhaliť všetky aimboty/ESP; podozrenia posudzovať pomocou serverovej telemetrie a manuálne. Externý anti-cheat iba ak používateľ v budúcnosti výslovne zmení rozhodnutie.
- Minimálne security testy: cudzí profile/item ID, neplatný/expirujúci token, nesprávne audience/issuer, podvrhnutý server, cross-expedition ticket, reuse/concurrent redeem, neautentifikované správy, opakovaný výsledok, replay/poškodený paket, voice leak, zmena epochy a ban počas relácie, chyba oprávnení admin API, výpadok identity providera. Fuzz parser v izolovanom testovacom prostredí, dependency/secret scanning v CI. Pred internetovým testom security review; toto je návrh, nie audit alebo záruka bezpečnosti.

## 12. Automatizované testovanie a CI/CD (schválené zásady; detaily návrh)

### 12.1 Testovacie vrstvy a nástroje
| Vrstva | Nástroje / rozsah |
|---|---|
| Unity unit / EditMode | Unity Test Framework (NUnit), čisté C# domain rules, inventár, stamina, zdravie, radio permissions, state machines |
| Unity PlayMode | Pohyb, CharacterController, prefaby, interakcie, uGUI, scene lifecycle; testy grafiky/audio iba tam, kde má runner potrebné zariadenie |
| Backend unit | JUnit Jupiter 6, Mockito podľa potreby, Quarkus service/domain pravidlá |
| Backend integration | @QuarkusTest + REST Assured, reálne PostgreSQL cez Testcontainers, Flyway migrácie, authorization a concurrency |
| Backend packaged | @QuarkusIntegrationTest, JVM artifact/container, HTTP a smoke test |
| Contract | JSON Schema katalógu a OpenAPI, shared fixtures pre C#/Java, kompatibilita protokolu, item ID a jednotiek |
| Multiplayer integration/E2E | Linux Dedicated Server + dva automatizované klienty, neskôr 4–6 a 12, testovacie mapy, simulovaný RTT/jitter/loss |
| Security/abuse | Validácia neplatných vstupov, cross-account operácií, duplicitných výsledkov, join/reconnect, spoofed roles, secret/dependency scanning |
| Performance a manuálne | Unity Profiler, frame/tick metriky, reálny Fedora notebook a Windows GTX 980 Ti; audio/horror/UX a Steam E2E |
- Odporúčanie: testy ako súčasť každej implementačnej úlohy, pri regresii najprv reprodukčný test. Kritické pravidlá ekonomiky, autorizácie, vlastníctva a idempotencie testovať aj pri chybách a súbehu, nie len happy path. Nezamieňať vysoké percento coverage za bezpečnosť. Schválený cieľ 80 % coverage pre kritické doménové moduly a povinné kritické scenáre bez ohľadu na percentá; návrh merať line coverage, reportovať branch coverage osobitne, určiť presný zoznam modulov a gate po baseline. Unity scenáre a grafické interakcie neposudzovať rovnakým coverage prahom.
- PostgreSQL rovnaká major vetva ako produkcia, oddelený dočasný test DB, Flyway spustiť od prázdnej DB aj upgrade z predchádzajúcej podporovanej verzie; H2/mocks nenahrádzajú skutočnú PostgreSQL concurrency/JSONB validáciu. Explicitný PostgreSQL Testcontainers resource používa používateľský Podman socket lokálne. Datasource Dev Services sú vypnuté. Ryuk vypíname iba pre lokálny rootless proces s vlastným upratovaním zdrojov. Docker CI zachováva predvolenú konfiguráciu. Zakázať prístup CI k prod databáze; seed iba syntetický.
- Steam API contract mock/stub pre automatizované testy (test ticket, expiry, Steam outage, owner/entitlement, neplatná identita). Test adapter iba dev/test, kontrola jeho neprítomnosti v release. Skutočný Steamworks integračný smoke test na riadne pridelenom AppID/test účtoch až po nastavení Steamworks; nie používateľské Steam poverenia v bežnej CI. Rovnako OIDC test service identity na izolovanom issuer. Zdroje času a RNG konfigurovať, seedovať testy, používať timeouty, čakať na readiness namiesto fixných sleep, logy a výsledky pri zlyhaniach.

### 12.2 Git workflow a reprodukovateľné buildy
- Monorepo; schválený GitHub Flow, chránená main, krátke feature/fix vetvy, pull request aj pri solo vývoji, zmeny po malých celkoch, squash merge ako návrh. Povinné relevantné CI checks (pozor na path filters a pending status: agregovaný gate musí prebehnúť vždy), vlastná kontrola diffu pred merge, nevyžadovať druhého človeka v solo repozitári. Main má byť spustiteľná; zakázať force push. Pri zmene kontraktov spustiť backend aj Unity validáciu. Nie automatický merge Codexu bez explicitného review.
- Unity verzia z ProjectVersion.txt a package lock, explicitné build profily, pin FishNet/Steamworks/Opus balíky na overené verzie, Maven Wrapper/Quarkus BOM/Java 25, Docker image verzie/digest a Git commit. .meta súbory vždy commitovať spolu s assetmi; Force Text, Visible Meta Files, kontrola unikátnych GUID a chýbajúcich meta, citlivosti veľkosti písmen na Linuxe. Git LFS pre veľké binárne assety (modely, textúry, audio podľa veľkosti), nie pre scény/prefaby/meta/skripty; verify LFS fetch pri CI (nebuildovať z pointerov). Unity Library/, Temp/, Logs/, obj/, Build/, UserSettings/ a backend target/ ignorovať. Lokálne .env, private licencie a tajomstvá mimo Git. Závislosti so známou licenciou; repo nie je automaticky synchronizovaný touto dokumentáciou.
- Build identity: semantic game version, immutable git SHA, protocol_version, catalog_version, backend/API schema compatibility. Zaznamenať checksums, manifest a test reports. Release buildovať raz pre konkrétnu revíziu; rovnaké artefakty propagovať do staging a prod, nerebuildovať z iného commit/tag. Provenance/SBOM podľa možností. Buildy a logy s obmedzenou retenciou (návrh 7–14 dní PR, 30 dní interné testy); release uchovať osobitne, nikdy server build do verejného Steam depotu.

### 12.3 Navrhované GitHub Actions
| Workflow | Trigger | Kroky |
|---|---|---|
| validate | PR / push main | lint, Git/meta/LFS, katalog schema, contract test, secret/dependency scan |
| backend-ci | PR / push main pri zmene backendu/contracts | Java 25 + ./mvnw verify, reálne PG test DB, JUnit reports, package |
| unity-ci | PR / main pri Unity/contracts zmenách, workflow_dispatch | pin editor, restore cache, EditMode a vybrané PlayMode, compile |
| build-game | main/manual/tag v trusted prostredí | Linux Dedicated Server, Windows x64 client, Linux x64 client; provenance, checksums; build profily |
| integration-e2e | nightly/manual po buildoch | Docker Compose staging-like backend+DB+test identity, headless server, automatické test clients, timeout, logy, cleanup |
| release-staging | manuálne / schválený tag | nasadenie presných testovaných artifacts na staging, migrácie a smoke |
| release-production | explicitné manuálne schválenie | backup/restore readiness, kompatibilita, drain sessions, nasadenie, smoke, monitoring a rollback plán |
- Schválený hybridný štart: GitHub-hosted Linux runner pre backend a validácie; Unity spočiatku lokálne na Fedore/Windows s rovnakými command-line skriptmi. Schválené GitHub Actions + GameCI; po overení Unity licencie a 6.7 image/runner support pridať GameCI unity-test-runner/unity-builder. Nevyžaduje sa kúpa Unity licencie/runnera bez schválenia; podmienky aktivácie, podporu targetov, licencie a náklady konkrétneho účtu zmerať. GitHub-hosted runner kvóty, LFS a artifact storage sledovať; nebuildovať všetky platformy pri každej malej zmene. Cache Unity Library per editor/target/package-lock a relevantný import hash; build musí prejsť aj cold import. Maven cache via wrapper/pom.
- Unity Dedicated Server build support modul samostatne nainštalovať (Linux), client target moduly podľa hosta a backendu Mono/IL2CPP; preferovať Linux build target na Linuxe, Windows artefakt podľa overenej cross-build podpory, inak Windows runner/desktop. Steamworks a Opus natívne pluginy správne vybrať podľa OS a CPU. Nezamieňať -batchmode -nographics klientskeho build-u s optimalizovaným dedicated server subtargetom. Headless PlayMode nie je náhrada GPU/mikrofón testu.
- GitHub Actions least privilege (contents: read bežný CI), pin actions full SHA, nepoužiť pull_request_target na spúšťanie neovereného PR kódu s právami/secrets, žiadne produkčné poverenia v testoch. Ak self-hosted runner, samostatný izolovaný runner/VM, iba dôveryhodné workflow, nepoužívať pracovný notebook alebo produkčný server pre cudzí PR kód; preferovať ephemeral. Release credentials a Steam build upload account s minimálnym scope v chránenom GitHub environment podľa možností plánu; deployment iba manuálne kontrolovaný, secrets never log. Testovať a redigovať artefakty.

### 12.4 Nasadenie a release
- Lokálne používame Rootless Podman s Podman Compose pre PostgreSQL a neskôr ďalšie služby. Quarkus môže bežať priamo na JVM a Unity Dedicated Server ako samostatný proces. Staging oddelené DB, credentials, test účty, server fleet a Steam branch. Produkcia neskôr VPS, image registry pre Quarkus a interné Linux server artifacts/container po overení dependencies. Docker Compose v MVP; orchestrácia viacerých serverov samostatne neskôr.
- Pred uvoľnením: ukončiť nové rezervácie na starej verzii, nechať aktívne 60-min expedície dokončiť alebo autorizovane vysporiadať bez duplicitnej výbavy, drain starý server; zachovať starý katalóg a protocol podľa kap. 7. Nasadiť backward-compatible migrácie (expand/contract), záloha s otestovaným restore, rollout a smoke test; rollback k predchádzajúcemu artefaktu iba ak DB kompatibilná, inak forward fix/riadená obnova so zachovaním potvrdených výsledkov. Žiadny automatický downgrade schémy ani wipe.
- Steam od začiatku ako auth integrácia, distribúcia test buildov až po AppID a nastavení depotov. SteamPipe/SteamCMD pre Windows/Linux klientské depoty, interná/private beta branch. Oddeliť upload a set-live operácie, pred verejným release manuálne schválenie. Dedikovaný server iba interný deployment v súlade so zrušením komunitných serverov; žiadny verejný depot serverového buildu. Produkčné tajomstvá mimo buildov. Steam upload workflow zatiaľ návrh bez vykonaného uploadu.

### 12.5 Akceptačné kritériá
- PR: relevantné testy zelené, kompilácia bez nových chýb, žiadne tajomstvá, contract validácia, reprodukčný/regresný test a krátky popis rizík. Kritické zlyhanie zablokuje merge; flaky test nesmie byť trvalo ignorovaný bez zdokumentovanej nápravy.
- MVP E2E: dva klienty sa prihlásia cez izolovaný test login, vytvoria loadout, pripoja sa, presunú predmet, PvPvE, jeden extrahuje a druhý zomrie, overí sa stav skladu po novom login; opakovaný result nezdvojí predmet. Overiť aj voice routing, infekciu, reconnect, network impairment. Skutočný Steam test zvlášť. Automatické klienty môžu použiť test harness bez GPU; nesmú poskytovať cheat funkciu v release.
- Výkon: reálny Fedora notebook 720p / 30 FPS (33,3 ms frame budget), Windows desktop 1080p / 60 FPS (16,7 ms); zmerať frame time p50/p95/p99 a 1% lows, CPU/GPU/RAM/VRAM, profil reprezentatívnej greybox a neskôr grafickej mapy, rovnaký scripted scenario; server 30 Hz pri 4–6 a potom 12 hráčoch podľa kap. 10. Ciele nie sú ešte merané. Výkonnostná CI na cloud CPU bez správnej GPU neposkytuje reprezentatívne FPS.
- Schválené: GitHub Actions + GameCI, hybridný runner, GitHub Flow, 80 % coverage kritických doménových modulov a povinné kritické scenáre, manuálne schválenie produkčného nasadenia; Unity EditMode/PlayMode, JUnit Jupiter 6/Mockito, REST Assured, PostgreSQL Testcontainers, automatizované multiplayerové testy, kontraktové a bezpečnostné testy, výkon na reálnom HW, Git LFS, automatizované buildy Windows/Linux klientov a Linux Dedicated Servera, SteamPipe, oddelené prostredia. Konkrétne workflow zatiaľ nevytvorené ani nespustené.

## 13. Spolupráca s ChatGPT a Codexom (schválené pravidlá)

### 13.1 Zdroje pravdy a rozdelenie úloh
- Používateľ je vlastník produktu a technický reviewer; schvaľuje dizajn, architektúru, závislosti, zmeny protokolu, databázovej schémy a produkčné nasadenie. ChatGPT pomáha s GDD/TDD, plánovaním, návrhom akceptačných kritérií a review. Codex CLI alebo VS Code pracuje v lokálnom checkout-e po zadaní konkrétnych úloh; tento dokument ani chat automaticky nemenia GitHub repo. Používateľ synchronizuje dokumenty do repozitára a medzi Fedora/Windows cez Git.
- Zdroje: docs/GDD.md (čo hra robí), docs/TDD.md (ako a schválené technické hranice), AGENTS.md (stručné trvalé pokyny pre agenta), GitHub Issues/PR (aktuálne zadania a dôkazy), docs/adr/ (rozhodnutia s dôvodom), docs/ROADMAP.md (míľniky), README.md (skutočne fungujúce setup a test príkazy). Neudržiavať paralelné nekonzistentné backlogy. Roadmap odkazuje na issues, nie duplikácia ich obsahu.
- AGENTS.md v koreňovom priečinku; neskôr menšie game/AGENTS.md a backend/AGENTS.md len ak potrebné odlišné lokálne pokyny. Codex načíta pokyny podľa svojho mechanizmu discovery (root až aktuálny priečinok pri štarte), preto spustiť z repo root alebo relevantného podpriečinka, explicitne prečítať pokyny pre dotknuté podstromy. Po zmene pravidiel nová relácia alebo znovu načítať dokument. AGENTS.md nie je mechanická bezpečnostná bariéra; pravidlá presadzovať aj reálnymi permission, testami a CI.
- Schválený jazyk: anglické identifikátory, kódové komentáre ak potrebné, test names, commity a API kontrakty; komunikácia a projektové vysvetlenia po slovensky. Nezavádzať novú architektúru na základe nejasného promptu. Konflikt schváleného GDD/TDD s requestom alebo zdrojovým kódom nahlásiť a vyriešiť pred zmenou dizajnu. Návrhy v TDD nie sú schválené požiadavky.

### 13.2 Workflow jednej implementačnej úlohy
1. GitHub Issue: identifikátor, dôvod, cieľ, scope/non-goals, relevantná kapitola TDD/GDD, akceptačné kritériá, test plan. Úloha má byť malá a samostatne overiteľná, nie celý inventory/combat/multiplayer naraz.
2. Čistý preflight v checkout-e: git status, relevantné AGENTS a dokumenty, existujúce implementácie, zistiť dostupné nástroje a test príkazy. Zachovať používateľove rozpracované zmeny. Pri konflikte, nejasnej produktovej požiadavke alebo zásadnej architektúre najprv krátky plán a schválenie; pri malej jasnej implementácii stačí zadaná úloha.
3. Používateľ založí alebo výslovne autorizuje feature/fix vetvu. Agent nemení main, neprepisuje históriu, nedáva force push. Jeden writer na vetvu/pracovný strom, pri paralelných úlohách samostatné vetvy/worktrees a explicitne rozdelený scope. Nezasahovať do rozpracovaných scén/prefabov iného procesu.
4. Najmenšia zmena, doplniť relevantné testy, pri regresii prvo reprodukčný test (red-green-refactor kde zmysluplné). Nespúšťať nedefinované shell príkazy alebo auto-install náhodných balíkov; overiť skutočne dostupný Unity editor/Java wrapper. Výkonnostná zmena najprv baseline. Nevytvárať fiktívny test výsledok.
5. Overenie: testy, build podľa prostredia, git diff --check, review diffu a súborov mimo scope; uviesť spustené príkazy, výsledky, nespustené testy a dôvod, riziká, potrebné manuálne Unity kroky. Agent nesmie skryť zlyhania, oslabiť test alebo maskovať produkčný problém.
6. Fresh-context review (nový Codex chat alebo človek) pre rizikové moduly, zamerané na regresie a bezpečnosť. Používateľ schváli PR/merge; commit/push/externé zápisy/deploy len s výslovným povolením. Skutočná CI a runtime meranie sú rozhodujúce, nie opis agenta. Nezačínať ďalšiu etapu bez zadania.

### 13.3 Programátorské a bezpečnostné zásady
- Unity: komponenty GameObject + čisté C#, manuálna DI, uGUI, .asmdef hranice, server-only vs shared a client; nepredvídať ECS, dodržať tick/authority, žiadna trvalá mutácia ScriptableObject item definícií. Ideálne editorové skripty pre reprodukovateľné prefab/scéna nastavenie keď vhodné; neprepisovať celé YAML scény bez potreby, GUID/meta zachovať. Pri manuálnych krokoch explicitný Inspector postup, scene/prefab paths a verifikácia. Nevyžadovať od agenta UI editora ak k nemu nemá prístup.
- Backend: Quarkus 3.40 LTS / Java 25 LTS / PostgreSQL, modulárny monolit, Maven Wrapper, Flyway, REST/JSON. Doménové pravidlá oddelené od HTTP a persistence podľa potreby; entity nevystavovať priamo, transakcie a autorizácia, SQL migrácie append-only pre už aplikované migrácie. Zákaz production DB v testoch. Žiadna paralelná nezávislá definícia item katalógu.
- Kvalita: čitateľnosť, malé zodpovednosti, explicitný stav, žiadne zbytočné abstrakcie, komentáre vysvetľujú dôvod. Preferovať existujúce code conventions. Formátovanie via .editorconfig/C# analyzers/Java format podľa dohody; verzie a nástroje až pri zakladaní projektu. Neformátovať unrelated files. Žiadne performance claims bez meraní.
- Bezpečnosť: workspace-write alebo ekvivalent obmedzený na projekt, najmenšie oprávnenia, nepoužívať unrestricted sandbox bypass; vykonanie externých operácií a nové závislosti s explicitným povolením, bezpečné oficiálne zdroje, žiadne účty/kľúče v promptoch/commitoch/logoch. Steam Publisher key iba backend secret. Žiadne klientom autoritatívne poškodenie/loot/currency, žiadny production debug auth ani cheat nástroj. Nevykonávať mazanie dát, reset --hard/clean, force push, zmenu práv alebo nasadenie bez explicitného schválenia. Rešpektovať skutočné sandbox obmedzenia; AGENTS nie je permission config.
- Dokumentácia: ak sa zmení kontrakt, aktualizovať schéma + fixtures + tests oboch jazykov. Ak sa zmení schválené rozhodnutie, najprv zaznamenať ADR (kontext, alternatívy, rozhodnutie, dôsledky, status), aktualizovať TDD až po schválení. Akceptačné kritériá a manuálne testy uviesť v PR.

### 13.4 Definition of Done
- Implementácia spĺňa všetky akceptačné kritériá a scope; bez nových nepovolených závislostí či nesúvisiacich zmien.
- Relevantné automatické testy a build prešli, alebo explicitne uviesť neoverené; kritický neoverený test znamená nie hotové na merge. Kritické doménové moduly 80 % coverage a povinné kritické scenáre.
- Zachovaná serverová autorita, transakčné invarianty, bezpečnosť, kompatibilita protokolu/katalógu/migrácií.
- Unity manual steps a reálne výkonnostné/Steam testy podľa potreby; kontrola zmenených scén a .meta.
- Git diff skontrolovaný, docs/ADR/issue aktualizované podľa potreby, review a merge schválené používateľom.
- Schválené: anglický kód a slovenská komunikácia/dizajnová dokumentácia; samostatná implementácia schválenej úlohy, plán pri komplexnej zmene; commit, push a merge výlučne po schválení používateľom; AGENTS.md, GitHub Issues, jedna vetva na úlohu, akceptačné kritériá, testy, code review, ADR, Definition of Done, schvaľovanie závislostí, zákaz neautorizovaných zmien databázy/architektúry, povinné výsledky a riziká, obmedzené oprávnenia. AGENTS.md aktualizované, ešte neprenesené do GitHub checkoutu. Konkrétne cesty/príkazy overiť pri bootstrap-e.

## 14. Implementačná roadmap MVP (východiskový plán)

Podrobný backlog s identifikátormi úloh, závislosťami a akceptačnými kritériami: docs/ROADMAP.md (samostatný dokument v1.0). Tieto ID sú plánovacie identifikátory, nie už vytvorené GitHub Issues. Pred implementáciou vytvoriť issue pre najbližšiu úlohu a schváliť prípadné nevyriešené technické rozhodnutia.

### 14.1 Zásady
- Najprv overiť najrizikovejšie predpoklady: editor/ovládače na Fedore, Windows/Linux buildy, FishNet na 30 Hz, predikcia, Steamworks, Opus a bezpečný transport. Steam integrácia od začiatku ako kontrakt a izolovaný adapter; produkčnú verifikáciu nemožno označiť za funkčnú bez vlastného AppID/partner oprávnení. Lokálny prototyp nesmie obchádzať produkčnú autentifikáciu.
- Najmenší walking skeleton: dva hráči v malej greybox, serverová simulácia, jeden predmet a extrakcia, následne perzistentná kompletná slučka. Už v prvom pohybovo-bojovom prototype merať sieť a CPU. Detailná grafika až po stabilnom loope.
- Budovať vertikálne funkčné prírastky, priebežne testovať na oboch OS a neskôr so 4–6 hráčmi; finalizovať MVP cez 12-player load test, nie predstierať dosiahnutú kapacitu. Žiadne dátumy bez odhadu dostupných hodín, merania velocity a opravy rizík.
- Uzavretý lokálny greybox MVP a internetový playtest sú rôzne gates: pred verejným testom šifrovaný autentifikovaný transport, verifikované Steam entitlements, služobné credentials, audit, backup/restore, moderácia, bezpečnostný review a manuálne nasadenie. Externý anti-cheat sa nepridáva. Nedostupný bezpečný transport blokuje internetový test; nie lokálny vývoj.
- Zachovať schválený rozsah GDD 16.2. Poistenie, plný taktický pohyb, komplexné zbrane/survival, crafting a modulárny úkryt, HUD okuliare, ďalšie mapy a komunitné projekty až neskôr; zložité oživenie a reconnect v ďalších míľnikoch (reconnect ticket v security architektúre už definovaný; minimálne bezpečné odpojenie a vysporiadanie v MVP povinné, plný návrat postavy podľa schválených pravidiel). Nezrušiť dlhodobé funkcie.

### 14.2 Míľniky
| ID | Etapa | Výstup / exit gate |
|---|---|---|
| M0 | Prostredie a repo | Editor, build targety, Git, dokumenty, test tooling a prázdny URP projekt na oboch OS; schválené verzie |
| M1 | Multiplayer walking skeleton | 2 klienti + Linux dedicated server; 30 Hz, pripojenie, pohyb, predikcia, jeden predmet, prototyp zásahu a extrakcie |
| M2 | Backend, Steam, inventár | lokálna Compose infra, test auth/Steam adapter, transakčný sklad, rezervácia a výsledok; E2E bez duplikácií |
| M3 | Perzistentný extraction loop a combat | 2D lobby, matchmaking, 2 zbrane návrh, health, loot, smrť/secure container, dynamická extrakcia, individuálny výsledok |
| M4 | Survival a PvE | hlad/smäd/krvácanie/radiácia, povrchový a podzemný mutant, základné hororové správanie |
| M5 | Zabudnuté mesto a Zóna | greybox 0,25 km², metro, loot rarity, anomálie/artefakty, emisia, čas a shelter |
| M6 | Komunikácia, elektronika a progres | Opus lokálne/radio + text, batérie, rušenie, infekcia, NPC noise, PDA/analóg navigácia, obchodník a príbehový uzol |
| M7 | Integrácia a playtesty | 4–6 hráčov kompletný loop, 12-load test, optimalizácia, security/Steam/backup gates, akceptácia MVP |
| M8 | Staging/uzavretá alfa | schválený hosting a licencie, bezpečný transport, Steam private branch, manuálne nasadenie po gate; samostatné rozhodnutie o verejnej alfe |

Paralelné risk spikes (lokálny Steamworks stub + skutočný AppID onboarding, audio capture/Opus, secure transport a headless target) začať v M0/M1, nevytvárať celý subsystém pred potrebou. M2/M3 oddelia perzistentné operácie od zjednodušeného prototypu M1. M6 integruje už overené voice technológie; neodkladať jej riziko na koniec.

### 14.3 Prvá úloha
BOOT-001: read-only audit Fedora notebooku a používateľovho lokálneho Git checkoutu. Zistiť aktuálny Unity Hub/editor/target modules, OS, CPU/RAM/GPU/vulkan dostupnosť, Git/LFS, Codex CLI, VS Code, Java 25, Docker/Compose. Nepoužiť sudo ani inštalovať/meniť nič; redigovať credentials a súkromné remote URL. Výstup: čo je potvrdené, čo chýba, navrhovaný presný postup s dôvodom a verziami, potrebné schválenia. Potom samostatná úloha inštalácie a bootstrap projektu. Po každom míľniku je používateľské review a až potom ďalšie issues.

## 15. Otvorené implementačné rozhodnutia a overenia

- Overiť kompatibilitu Fedory, Unity, URP a grafických ovládačov.
- Overiť schválené výkonnostné ciele meraním; potvrdiť cieľové platformy.
- Overiť schválený FishNet, dedikovaný Linux server a štartovací tick rate prototypom. Opus + FishNet a komunikačné pravidlá schválené; overiť konkrétne balíky, routing, batérie a rádiové parametre.
- Predikcia, synchronizácia a projektilový catch-up schválené; overiť ich prototypom.
- Steam, join/reconnect ticket, OAuth2 Client Credentials a server-only anti-cheat schválené; overiť AppID/Steamworks, konkrétny service identity provider a bezpečný transport pred verejným testom. Spresniť relačnú schému a politiku obnovy expedícií.
- Architektúra Unity, CI/CD a pravidlá spolupráce s Codexom schválené; implementačná roadmap v1.0 pripravená, validovať míľniky pri realizácii. Otvorené zostávajú najmä konkrétne čísla patchov/balíkov, service identity provider, bezpečný transport, schéma a politika obnovy, balanc NPC/rádia/loot, akceptačné tolerancie výkonu a náklady hostingu. Nie sú blokérom samotného read-only bootstrap auditu.

## 16. Oficiálne referencie (overené 17.12.2026)

- Unity 6.7 LTS: https://unity.com/blog/unity-6.7-lts-is-now-available
- Systémové požiadavky 6.7: https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- Unity Hub na Linuxe: https://docs.unity.com/en-us/hub/install-hub-linux
- Render pipelines: https://docs.unity3d.com/Manual/render-pipelines.html

- FishNet: https://fish-networking.gitbook.io/docs/
- FishNet predikcia: https://fish-networking.gitbook.io/docs/guides/features/prediction
- FishNet Raycast: https://fish-networking.gitbook.io/docs/guides/features/lag-compensation/raycast
- Mirror: https://mirror-networking.gitbook.io/docs/manual/general/client-side-prediction
- NGO 2.4.2: https://mp-docs.dl.it.unity3d.com/netcode/current/advanced-topics/client-anticipation/
- Netcode for Entities: https://docs.unity3d.com/Packages/com.unity.netcode@1.6/manual/prediction.html
- Fusion: https://doc.photonengine.com/fusion/v2/manual/network-topologies
- Fusion lag compensation: https://doc.photonengine.com/fusion/v2/manual/advanced/lag-compensation
- Fusion plány: https://www.photonengine.com/fusion/pricing

- Java LTS: https://www.oracle.com/java/technologies/java-se-support-roadmap.html
- PostgreSQL transakcie: https://www.postgresql.org/docs/current/tutorial-transactions.html
- PostgreSQL constraints: https://www.postgresql.org/docs/current/ddl-constraints.html
- PostgreSQL isolation: https://www.postgresql.org/docs/current/transaction-iso.html
- OWASP REST Security: https://cheatsheetseries.owasp.org/cheatsheets/REST_Security_Cheat_Sheet.html

- Quarkus LTS: https://quarkus.io/releases/
- Quarkus REST: https://quarkus.io/guides/rest/
- Quarkus Hibernate ORM Panache: https://quarkus.io/guides/hibernate-orm-panache/
- Quarkus Flyway: https://quarkus.io/guides/flyway/
- Quarkus transakcie: https://quarkus.io/guides/transaction/
- Quarkus OIDC: https://quarkus.io/guides/security-openid-connect/

- PostgreSQL zámky: https://www.postgresql.org/docs/18/explicit-locking.html
- PostgreSQL UUID: https://www.postgresql.org/docs/18/datatype-uuid.html

- Unity 6.7 Assembly Definition Files: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/script-compilation/assembly-definition-files
- VContainer (voliteľná alternatíva): https://vcontainer.hadashikick.jp/

- Opus: https://opus-codec.org/
- FishNet Broadcasts: https://fish-networking.gitbook.io/docs/guides/features/network-communication/broadcasts
- Dissonance platformy a sieť: https://placeholder-software.co.uk/dissonance/
- Dissonance výber siete: https://placeholder-software.co.uk/dissonance/docs/Basics/Choosing-A-Network.html
- Vivox kanály: https://docs.unity.com/en-us/vivox-unity/developer-guide/channels/channel-types
- Vivox access tokens: https://docs.unity.com/en-us/vivox-unity/access-token-guide/access-token-guide-toc
- Steam Voice: https://partner.steamgames.com/doc/features/voice

- FishNet TimeManager: https://fish-networking.gitbook.io/docs/fishnet-building-blocks/components/managers/time-manager
- FishNet Controlling an Object: https://fish-networking.gitbook.io/docs/guides/features/prediction/creating-code/controlling-an-object
- FishNet Prediction Interpolations: https://fish-networking.gitbook.io/docs/guides/features/prediction/interpolations
- FishNet Projectiles: https://fish-networking.gitbook.io/docs/guides/features/lag-compensation/projectiles
- FishNet NetworkObserver: https://fish-networking.gitbook.io/docs/fishnet-building-blocks/components/network-observer

- Quarkus OIDC bearer auth: https://quarkus.io/guides/security-oidc-bearer-token-authentication/
- Keycloak configuration: https://www.keycloak.org/server/configuration
- OAuth native apps RFC 8252: https://www.rfc-editor.org/rfc/rfc8252.html
- OAuth security BCP RFC 9700: https://www.rfc-editor.org/rfc/rfc9700.html
- Steam auth: https://partner.steamgames.com/doc/features/auth
- FishNet Authenticator: https://fish-networking.gitbook.io/docs/fishnet-building-blocks/components/utilities/authenticator
- FishNet Transports: https://fish-networking.gitbook.io/docs/fishnet-building-blocks/transports
- FishNet Tugboat: https://fish-networking.gitbook.io/docs/fishnet-building-blocks/transports/tugboat
- EOS Anti-Cheat platform overview: https://dev.epicgames.com/docs/epic-online-services/accounts-and-social/crossplay/crossplay-introduction

- Unity command-line builds: https://docs.unity.com/en-us/engine/6000.7/manual/building-and-publishing/build-command-line
- Unity test runner CLI: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/test-framework-introduction/running-tests/run-tests-from-command-line
- Unity Dedicated Server: https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/dedicated-server/introduction
- Quarkus testing: https://quarkus.io/guides/getting-started-testing/
- Quarkus Dev Services: https://quarkus.io/guides/dev-services/
- GameCI test runner: https://game.ci/docs/github/test-runner/
- GameCI builder: https://game.ci/docs/github/builder/
- GitHub Actions security: https://docs.github.com/en/actions/reference/security/secure-use
- SteamPipe: https://partner.steamgames.com/doc/sdk/uploading

- Codex AGENTS.md: https://learn.chatgpt.com/docs/agent-configuration/agents-md
- Codex workflow: https://developers.openai.com/cookbook/examples/codex/iterating-development-workflows-with-codex
