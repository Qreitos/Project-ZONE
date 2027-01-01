# Implementačný plán MVP

**Verzia:** 1.0 – východiskový plán; poradie a detaily validovať s používateľom pri implementácii  
**Dátum:** 17.12.2026  
**Zdroje:** GDD v1.3, TDD v1.0, schválené AGENTS.md  
**Stav:** Plán realizácie. Skutočné výsledky uvádzame v [technických overeniach](README.md) a v príslušných úlohách GitHub. Sieť a hlas aktualizované 22.12.2026 podľa [ADR-0002](adr/ADR-0002-photon-fusion-and-voice.md).

## 1. Cieľ a hranice

Hrateľný greybox MVP originálnej hardcore survival FPS PvPvE pre PC (Windows/Linux), prvá mapa Zabudnuté mesto (0,25 km², paneláky, obchody, povrch a podzemné metro). Skupiny do 4, prvé testy 4–6 hráčov a následný test 12. Expedičná slučka: 2D lobby a výbava → vstup na oficiálny dedikovaný server → PvPvE, loot, úloha, survival, anomálie a emisia → extrakcia alebo smrť → konzistentne uložený výsledok a individuálny progres.

Schválený technologický stack je záväzný podľa TDD. Rozšírenia ako poistenie, plný taktický pohyb, komplexný barter, crafting/úkryt a okuliare s HUD zostávajú v dlhodobom GDD, nie v základnej implementačnej slučke MVP. Oživenie a plný reconnect sú ďalšie míľniky podľa GDD; bezpečné odpojenie, ochrana držby, vysporiadanie a návrh samostatného reconnect ticketu už sú súčasťou TDD. Pri rozdiele sa najprv schváli detail, nie svojvoľná zmena dizajnu.

## 2. Pravidlá realizácie

- Jeden issue = jeden ohraničený prírastok s akceptačnými kritériami; ak riadok predstavuje viac práce, rozdelí sa na menšie issues pred implementáciou.
- GitHub Flow, vetva na úlohu, relevantné testy a kontrola zmien. Koordinátor môže pokračovať až po otvorenie PR podľa [AI-003](../AGENTS.md#ai-003-task-permissions). Každé zlúčenie schvaľuje vlastník. Pri zložitej zmene najprv plán.
- Závislosti v tabuľkách sú tvrdé vstupné podmienky alebo predchádzajúce výsledky. Súbežné úlohy možno riešiť len s oddeleným scope/checkoutom. Jeden vývojár nech začína sekvenčne.
- Testovať lokálne na Fedore a Windows, pravidelne ukladať pozorované merania. Neoznačiť míľnik ako splnený, ak kritický test zlyhal alebo neprebehol. Každý exit gate schvaľuje vlastník.
- Bez skutočnej dostupnosti pracovných hodín a prvých meraní neuvádzať záväzný termín. Po M1 zmieriť rozsah a odhad podľa pozorovanej rýchlosti. Meranie progress podľa exit gates, nie počtu riadkov kódu.

## 3. M0 – vývojové prostredie a repository foundation

Závislosti: používateľov lokálny checkout, Unity Hub už nainštalovaný, prístup k Windows desktopu. Žiadne rozšírenie oprávnení bez súhlasu.

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| BOOT-001 | Read-only audit Fedora a checkout | – | Report verzií OS/GPU, Git/LFS, Unity, Codex, VS Code, Java, kontajner toolchain a chýbajúce kroky; žiadne zmeny |
| BOOT-002 | Unity 6.7 LTS a build moduly, GPU smoke | BOOT-001 | Presný dostupný patch overený v Hub, editor spustený na Fedore; Linux/Windows client a Linux Dedicated Server moduly podľa podpory hosta |
| BOOT-003 | Repo foundation a dokumenty | BOOT-001 | Existujúci checkout zachovaný, dokumenty v docs/, AGENTS v root, .gitignore/.gitattributes/LFS, .editorconfig, README, bez secrets |
| BOOT-004 | URP projekt, build profily, Git meta/serialization | BOOT-002, BOOT-003 | Prázdna scéna, verzia/lock, Visible Meta Files, Force Text, klient aj server build smoke; Windows import bez konfliktov |
| BOOT-005 | Java/Quarkus a PostgreSQL toolchain | BOOT-001, BOOT-003 | Java 25, Maven Wrapper/Quarkus 3.40 BOM, PostgreSQL 18.7 s digestom, Rootless Podman a Podman Compose smoke, izolované Testcontainers cez používateľský socket, bezpečný cleanup, oddelené dev/test |
| BOOT-006 | Test foundation a backend CI | BOOT-004, BOOT-005 | EditMode/PlayMode smoke, JUnit Jupiter 6/Testcontainers a GitHub Actions backend vrátane overenia Docker kompatibility; GameCI licenčný test zatiaľ oddelený |
| RISK-001 | Steamworks onboarding/spike | BOOT-004, BOOT-005 | Stav AppID/partner oprávnení, wrapper Windows/Linux overený alebo blok zdokumentovaný; izolovaný test adapter, žiadny produkčný bypass |
| RISK-002 | Photon Voice 2 a Opus | BOOT-004 | Zachytávanie, kódovanie a prehrávanie na Windows a Linuxe, latencia, CPU, licencia, verzie SDK a možnosti vynútenia oprávnení pred doručením. Overiť spracovanie zvuku u poskytovateľa bez nahrávania a prepisu |
| RISK-003 | Ochrana prenosu vo Fusion | BOOT-004 | Overiť identitu prideleného servera, integritu, šifrovanie a ochranu pred opakovaním správ, spoľahlivý aj nespoľahlivý prenos, kompatibilitu, MTU a latenciu. Zdokumentovať prekážky |

Gate M0: čistý checkout, spustiteľný URP editor na Fedore, otvorenie projektu na Windows, build smoke a test tooling. RISK-001–003 sú časne spustené samostatné rizikové úlohy; ich spike report sa vyhodnotí M1, produkčné blokery ostávajú explicitne otvorené. GameCI je schválený postup, ale Unity hosted run až po licenčnom a 6.7 overení.

## 4. M1 – multiplayer walking skeleton

Použiť skúšobnú scénu a izolované vývojové lístky bez reálnych údajov.
[NET-000](engineering/NET-000.md) zaznamenáva aj otvorené skúšky z
[úlohy #14](https://github.com/Qreitos/Project-ZONE/issues/14).
Pre NET-001 je vstupnou podmienkou časť NET-000 týkajúca sa kompatibility SDK.
Dôkazy zo skutočnej siete a hlasu postupne doplnia úlohy priradené
v [ADR-0002](adr/ADR-0002-photon-fusion-and-voice.md). Každé kritérium ostáva
otvorené až do preukázania výsledku.

[Živá skúška NET-001](engineering/NET-001.md) prešla 28. decembra 2026
v izolovanej aplikácii. Dedikovaný Linux server aj klienti Linux a Windows
zaznamenali 95 krokov. Overili sme aj odmietnutie neplatného lístka na
úrovni udalostí Fusion a predčasné odpojenie klienta Windows.

Vlastník 28. decembra 2026 schválil začiatok lokálnej implementácie
[NET-002 na Fedore](engineering/NET-002.md) ešte pred dokončením
spoločnej skúšky NET-001 s Windows. Tá prešla v ten istý deň.

[Automatická skúška NET-003](engineering/NET-003.md) prešla 28. decembra
2026 v izolovanej relácii Linux a Windows. Oba klienty predikovali vlastný
pohyb a zobrazovali medzipolohy druhého hráča. Obe diagnostické relácie
prešli. Pri prvom pripojení z Windows mal každý klient 5 korekcií pri
zámerných zastaveniach. Pri druhom pripojení z Windows sa 39 zo 43
korekcií tohto klienta prekrývalo s čakaním na vstup alebo s medzerami
v jeho dostupnosti. Príčina medzier zostáva otvorená.

29. decembra prešla na Fedore automatická skúška s dvojtikovou náhradou.
Pri ručnej skúške vlastník potvrdil plynulý pohyb. Riadená skúška na Fedore
overila dve náhrady, zastavenie a obnovenie pohybu. Pri kontakte hráčov
sa opakovali korekcie aj s úplným vstupom. Po doplnení predikcie zrážok
a obmedzeného odhadu ústupu v R2 klesol ich počet pri kontakte z 93 na 2
pri 95 kontaktných tikoch v každom behu. Prvý ručný beh R2 na Fedore
prekročil časový limit. Opakovanie s rovnakou zostavou prešlo bez korekcií
polohy a bez medzier po prvom vstupe. Vlastník potvrdil dobrý priebeh.
Príčina prvého vypršania limitu a overenie R2 na Windows zostávajú otvorené.

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| NET-000 | Izolované skúšky Photon | BOOT-006 | Pred integráciou vyriešiť chyby čistého importu v Unity 6.7, overiť spracovanie `PhotonVoice.Fusion` a kompatibilné verzie. Zaznamenať aj zlyhané a neoverené kritériá F1–F5 a V1–V6 |
| NET-001 | Fusion 2, oddelený štart servera a klientov | BOOT-004, BOOT-006, NET-000 (kompatibilita SDK) | V testovacej aplikácii Fusion Linux server v `GameMode.Server` pri 30 Hz pripojí klientov Linux a Windows v `GameMode.Client`. Overiť spoločnú mapu podľa cesty pri rôznych indexoch, synchronizáciu objektu a odmietnutie neplatného vývojového lístka pred replikáciou |
| NET-002 | [CharacterController, vstupy a FPS kamera](engineering/NET-002.md) | NET-001 | Predvolená chôdza, beh, šprint, prikrčenie, ľahnutie a vykláňanie do strán podľa [GDD § 6.2](GDD.md#62-pohybové-mechaniky-schválené). Overiť kolízie pri pohybe, zmene postoja a vyklonení aj testovateľnosť lokálneho stavu. |
| NET-003 | Predikcia, korekcie a interpolácia vo Fusion | NET-002 | Dva klienty vidia pohyb, vlastný pohyb reaguje bez čakania na RTT, korekcie a 2-tick interpolácia merané |
| NET-004 | [Autoritatívna interakcia/loot fixture](engineering/NET-004.md) | NET-001, NET-003 | Dva súbežné pokusy o jeden predmet: práve jeden úspech, odmietnutý neplatný dosah |
| NET-005 | [Základný serverový projektil a zdravotný fixture](engineering/NET-005.md) | NET-003 | Server rozhoduje o zásahu a smrti, klient predikuje efekty, žiadna duplicitná spotreba/poškodenie |
| NET-006 | [Statická extrakcia a ukončenie relácie](engineering/NET-006.md) | NET-004, NET-005 | Dve testovacie postavy ukončia reláciu, death/extract stav je autoritatívny |
| NET-007 | [Meranie siete a simulácie pohybu](engineering/NET-007.md) | NET-003, NET-006 | Baseline RTT/jitter/loss, tick time, correction a bandwidth; Linux/Windows porovnanie, kritické regresie zachytené |
| NET-008 | Protokol, relevance a verzie | NET-003, NET-004 | Reject nekompatibilných buildov, overiť skutočne prijaté objekty pri zmene vzdialenosti a zóny aj zánik viditeľnosti, súkromné dáta nedostáva cudzí klient |

Gate M1: 2 klienti a samostatný Linux server, pohyb, výstrel, predmet, smrť/extrakcia, sieťová baseline. Ďalšia etapa až po posúdení technických rizík (Steam, Photon Voice 2 s Opus, transport Fusion). Nevyžaduje sa ešte hotový loot/ekonomika ani historická balistika.

## 5. M2 – backend, autentifikácia a perzistencia

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| API-001 | Quarkus modulárny základ a health | BOOT-005, BOOT-006 | Prenositeľný Compose backend/PG, Flyway inicializácia, health, test DB, no production secrets |
| API-002 | ItemDefinition katalóg/kontrakty | API-001, NET-004 | JSON Schema, stabilné ID, verzia, jednotky a fixtures validované Java/C# |
| AUTH-001 | Steam verifikácia a account/profile | API-001, RISK-001 | Steam adapter a izolované kontraktové testy; skutočný Steam smoke iba po AppID; neoverený SteamID neautorizuje request |
| AUTH-002 | Service accounts a API autorizácia | API-001 | Vybraný IdP schválený, OAuth2 credentials, role/audience/epoch, cudzí profile/item ID odmietnutý |
| INV-001 | ItemInstance/UUID, location a hierarchické kontajnery | API-002 | Relačná schéma, typed JSONB, FK, jeden vlastník, validácia vnorenia/bez cyklov |
| INV-002 | Grid/stacking/slot rules | INV-001 | Kolízie, rotácie, hmotnosť, stack split/merge, testy Java/C# kontraktov |
| INV-003 | Perzistentný stash/wallet a audit | AUTH-001, INV-002 | Transakčný presun, súbeh a opakovaný request nemajú duplicitný efekt |
| EXP-001 | Rezervácia loadoutu a join ticket | INV-003, AUTH-002 | Atomická rezervácia, 1 aktívna účasť, expirujúci jednorazový ticket, concurrent redeem |
| EXP-002 | Výsledky, custody, idempotencia | EXP-001, NET-006 | Extraction/death, predmet prenesený A→B, retry správny výsledok, žiadne duplikácie |
| EXP-003 | Checkpointy, outbox, fencing, odpojenie | EXP-002 | Durable výsledok, retry po výpadku, stará server epoch nemôže zapisovať, recovery policy najprv schváliť |
| AUTH-003 | Autorizácia vo Fusion a bezpečné opätovné pripojenie | EXP-001, AUTH-002, NET-001, RISK-003 | Pred vytvorením postavy a replikáciou server overí a spotrebuje lístok cez Quarkus. Overiť cudzí, expirovaný a opakovaný lístok, samostatný lístok na návrat a jedinú aktívnu generáciu spojenia bez duplikácie výbavy. Plný návrat podľa schválenej hernej politiky |
| API-003 | Security a E2E backend test suite | EXP-003, AUTH-003 | Neplatný token, súbeh, replay, DB restart, invarianty a coverage gate pre kritické moduly |

Gate M2: hráčsky profil, sklad, rezervácia a vysporiadanie výsledku prežijú reštart; retry a súbehy nespôsobujú duplikáciu. Pri absencii reálneho Steam AppID je stav lokálneho testu jasne označený. Pre internetový test je reálny Steam a secure transport nevyhnutný.

## 6. M3 – perzistentný extraction loop a combat

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| UI-001 | uGUI lobby a login flow | AUTH-001 | Stav prihlásenia, profil, chyby a load/retry bez vystavenia tokenov |
| UI-002 | Stash/loadout/secure container UI | INV-003, UI-001 | Grid, rotácia, vybrané equipment sloty, hmotnosť a serverové potvrdenie; chránený kontajner podľa schválených obmedzení |
| MM-001 | Matchmaking a skupiny do 4 | EXP-001, UI-001 | Len oprávnení hráči, priradenie oficiálnej relácie, členovia skupiny a friendly fire |
| EXP-004 | Prechod lobby → expedícia → lobby | MM-001, AUTH-003, EXP-002, UI-002 | 2 klienti, join, inventory transfer, extraction/death a reload stash |
| WPN-001 | Základné zbrane, zásobníky, komora a ammo | NET-005, API-002 | Návrh 2 jednoduchých zbraní, stav zásobníka, spotreba, kontrola munície a spätný ráz; iba server rozhoduje |
| CMB-001 | Projektilový solver, hitboxy, body zones | WPN-001, NET-005 | Segment collision, gravitácia, pooling efektov, basic poškodenie a liečenie |
| CMB-002 | História hitboxov a bounded catch-up | CMB-001, NET-007 | Max 150 ms, server validuje čas, pohyblivá prekážka, stale/replay a packet loss test; fallback pri chýbajúcej histórii |
| EXP-005 | Dynamické extrakcie a timeout | EXP-004 | Validácia bodu, individuálna/tímová extrakcia podľa podmienok, konfigurovateľných 60 min (krátky dev timer), timeout pravidlo najprv schváliť |
| LOOT-001 | Loot v relácii, smrť a chránený kontajner | EXP-004, CMB-001, UI-002 | Logická generácia loot fixture, drop po smrti, presun na iného hráča, chránený obsah iba podľa povolených pravidiel |

Gate M3: prvý celý extrakčný loop s PvP: výber výbavy, vstup, zásah, loot, smrť/extrakcia a opakovane overený sklad. Až tu má zmysel rozsiahlejší obsah. Poistenie zatiaľ nie.

## 7. M4 – survival a PvE

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| SUR-001 | Hlad, smäd, stamina a záťaž | NET-003, INV-002 | Serverové časové hodnoty a spotreba, základné modifikátory pohybu, HUD feedback |
| SUR-002 | Body damage, krvácanie, liečenie | CMB-001, SUR-001 | Časti tela, základné zranenie a krvácanie, liečenie, automatická obnova medzi expedíciami |
| SUR-003 | Radiácia a ochrana | SUR-002 | Autoritatívna expozícia a damage, bezpečná oblasť/ochrana podľa zjednodušeného pravidla |
| NPC-001 | Serverová navigácia a perception | NET-008, CMB-001 | NavMesh, zrak/zvuk, patrol/chase a serverový damage; klientska prezentácia |
| NPC-002 | Povrchový mutant | NPC-001 | Jednoduché správanie a spawn, fungujúci PvE konflikt/loot |
| NPC-003 | Podzemný mutant a horror | NPC-001 | Nebezpečnejší mutant, tma, zvuk, náhodné horror encounter v test zóne, nastaviteľná intenzita podľa GDD |

Gate M4: dva rôzne NPC, základné survival mechaniky a boj, test s hráčmi pri zachovaní serverovej autority. Neimplementovať všetky dlhodobé debuffy naraz.

## 8. M5 – Zabudnuté mesto, loot a Zóna

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| MAP-001 | Greybox mapy 0,25 km² | NET-008, NPC-001 | Jedna scéna, cca 500×500 m ak štvorcová, paneláky/obchody/metro, kolízie, navigácia, povrch/metro akustické zóny |
| MAP-002 | Spawn, loot a extraction layout | MAP-001, EXP-005, LOOT-001, NPC-002, NPC-003 | Bezpečné spawny, vybrané dynamické extrakcie, logické loot oblasti, risk/reward podzemia |
| ZONE-001 | Anomálie a detektor | MAP-001, SUR-003 | Jeden základný typ hazardu, serverová validácia a detekcia |
| ZONE-002 | Artefakty a vzácnosť | ZONE-001, LOOT-001 | Jeden typ artefaktu, kontajner podľa schválenej MVP politiky, vzácnosť farebne v popise, serverový drop |
| ZONE-003 | Radiačná emisia, shelter a relokácia | ZONE-001, ZONE-002, EXP-005 | Varovanie, úkryt/účinky, server presúva aktívne anomálie a nenájdené artefakty (získané nekopíruje), ukončenie emisie |
| MAP-003 | Minimal audio/lighting a podmienky expedície | MAP-002, ZONE-003 | Čitateľné svetlo/tma, základné ambienty a priestorový zvuk, postupné zhoršenie podmienok, prvé perf meranie |

Gate M5: greybox Zabudnuté mesto s metrom, survival, PvPvE, dynamická extrakcia a emisia. Rozsah mapy, hustota loot/NPC a počty obsahových typov sú východiská na balans.

## 9. M6 – komunikácia, elektronika, progres a ekonomika

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| VOI-001 | Photon Voice 2, Opus a oddelené PTT | RISK-002, NET-001 | Overiť prenos aj prehrávanie hlasu v oboch smeroch medzi klientmi Windows a Linux, ohraničené fronty, jitter buffer a ovládanie mikrofónu. Porovnať pravidlá servera s príjmom pred filtrovaním aj pri vlastnom odbere. Oprávnený klient prijíma rámce, nepovolený žiadne. Bez záznamu zvuku |
| VOI-002 | Lokálny hlas a text | VOI-001, NET-008, MAP-001 | 25 m lokálny hlas, tlmenie a zóny, text serverovo autorizovaný, block/mute |
| ELE-001 | Radio item, frekvencie, batéria | INV-002, VOI-001 | Server mení zapnutie/spotrebu/frekvenciu, stav itemu sa uloží |
| VOI-003 | Rádiový routing, rušenie, odpočúvanie | ELE-001, VOI-002 | Dynamický dosah, rovnaký kanál aj medzi cudzími, bez neoprávnených packetov, efekty, lokálna počuteľnosť bez dvojitého prehratia |
| ELE-002 | PDA, fiktívny hack a AI infekcia | ELE-001, VOI-003, MAP-001 | Stanica odhalí povolené frekvencie, riziko infekcie, rádio/PDA vypnuté, lokálny hlas a papierová mapa/kompas ostanú použiteľné |
| VOI-004 | NPC noise a lifecycle voice | VOI-003, NPC-001, EXP-005 | Mutant reaguje na herný zvuk reči aj pri rádiovom PTT, smrť/extrakcia ukončí kontakt so živými. Po zmene generácie staré spojenie nesmie vysielať ani prijímať, nové vyžaduje autorizáciu. Oneskorené rámce starého spojenia sa neprehrajú |
| ECO-001 | Obchodník a mena | INV-003, UI-001 | Jedna mena, nákup/predaj, dostatočný zostatok, audit a žiadna duplicitná platba |
| QST-001 | Prvá úloha a komunikačný uzol | EXP-002, ELE-002, MAP-002, ECO-001 | Zbieranie komponentu, individuálne uložené dokončenie, prvý uzol a informácia o budúcom odomykaní mapy |
| UI-003 | Minimal HUD, health a analógové pomôcky | SUR-002, ELE-002, UI-001 | Stav zdravia v samostatnom okne, papierová mapa a kompas, 720p/1080p čitateľnosť |

Gate M6: všetky schválené MVP mechaniky sú v základnej podobe integrované; voice je povinný, nie voliteľný doplnok. Prvá úloha pre komunikačný uzol nevyžaduje druhú mapu. Modelovanie mesh siete, pokročilé hacky a celé technické stromy až neskôr.

## 10. M7 – integrovaný MVP, stabilizácia a výkon

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| QA-001 | E2E matrix kritických scenárov | gates M3–M6, API-003 | Login/loadout/loot/PvPvE/emisia/extract/death/reload, retry, prenos vlastníctva, voice a AI infekcia |
| QA-002 | Playtest 4–6 hráčov, skupiny do 4 | QA-001 | Kompletná slučka, PvP/PvE, horor a risk/reward; evidence a prioritizovaný bug backlog |
| QA-003 | Záťaž pri 4–6 a potom 12 klientoch | QA-001, NET-007 | 30 Hz, p50/p95/p99, prenosy a latencia pohybu a hlasu, NPC, korekcie. Samostatne merať Fusion a Voice vrátane 12 súčasných vysielačov so syntetickým signálom. Overiť výpadok Photon Cloud pri štarte, počas hry a pri návrate. Preťaženie a 60 Hz porovnať po základnom meraní |
| PERF-001 | Fedora + Windows performance | QA-001, MAP-003 | 720p/30 FPS notebook, 1080p/60 FPS desktop; merať frame times/1% low, CPU/GPU/RAM; zdokumentovať nedosiahnuté ciele |
| SEC-001 | Security hardening a abuse test | AUTH-003, VOI-004, API-003, RISK-003 | Overiť šifrovanie a integritu Fusion a Voice samostatne, identitu servera, lístky, revokáciu hlasu, generácie spojení a nedoručenie pred filtrovaním, rate limits, privacy, server-only anti-cheat, žiadny dev bypass v release, report/ban/admin MFA |
| OPS-001 | Restore a release smoke | EXP-003, API-003, BOOT-006 | Backup/restore, drain 60-min relácií, migrations, staging isolation, immutable artifacts, rollback/forward fix plán |
| CI-001 | GameCI build automation | BOOT-006, QA-001 | Licencie a 6.7 overené, EditMode/PlayMode, build Windows/Linux client + Linux dedicated, test reports; pri blokovaní zdokumentovaný lokálny postup |
| QA-004 | MVP acceptance a triage | QA-002, QA-003, PERF-001, QA-001 | Vlastník schváli scope a výsledky; kritické chyby otvorené znamenajú gate nesplnený |

Gate M7: uzavretý greybox MVP overený 4–6 hráčmi a 12-load testom; dosiahnutie výkonu sa musí doložiť meraním. Ak niektoré ciele neprešli, opravný backlog a nové meranie, nie fiktívny úspech. SEC/OPS/CI sú gates pre nasadenie, môžu zostať blokermi internetového testu, nie dôvodom zamaskovať stav lokálneho MVP.

## 11. M8 – staging a uzavretá alfa

| ID | Úloha | Závisí od | Akceptácia |
|---|---|---|---|
| REL-001 | Steamworks reálny test a entitlement | AUTH-001, RISK-001 | Vlastný AppID, bezpečné overenie ticketu/ownership, test Windows/Linux |
| REL-002 | SteamPipe klientské depoty, private branch | CI-001, REL-001 | Build upload na internú vetvu po schválení; žiadny serverový depot ani set-live verejnej verzie |
| REL-003 | VPS staging deployment | SEC-001, OPS-001, QA-004 | Schválený hosting a náklady podľa meraní pre server, backend, Fusion a Voice, bezpečný prenos, service credentials, firewall, oddelené DB, monitoring, restore; manuálne schválenie |
| REL-004 | Uzavretý internetový playtest | REL-002, REL-003, QA-004 | Oprávnení testeri 4–6, stabilita a load test; zber feedbacku bez hlasových nahrávok, incident response |

Gate M8: prechod na verejnú alfu nie je automatický. Vyžaduje samostatné schválenie vlastníka, funkčný Steam, overenú bezpečnosť, prevádzku/moderáciu a náklady. Iba serverový anti-cheat; žiadny externý ani vlastný kernel driver.

## 12. Hrubá mapa závislostí

M0 → M1 → M2 → M3 → M4/M5 → M6 → M7 → M8.

RISK-001 (Steam), RISK-002 (Voice 2 s Opus) a RISK-003 (ochrana prenosu Fusion) začínajú časne v M0/M1; ich produkčné potvrdenie blokuje súvisiace funkcie a verejný test, nie každú lokálnu úlohu. MAP-001 môže začať po M1/NPC-001 ako malá schválená paralelná úloha. Konkrétne zmeny komplexných systémov najprv rozplánovať, napr. INV-002 na grid, stacking, slots a fixtures.

Rozsah je ambiciózny pre solo vývojára. Bez kalendárneho odhadu: prvý praktický míľnik je M1, prvý preukázateľne hrateľný perzistentný loop je M3; až po ňom pridávame šírku obsahu. Prioritizovať kvalitu a testy pred počtom funkcií. Zmenšenie schváleného MVP výlučne po dohode s vlastníkom.

## 13. Prvá konkrétna úloha pre Codex – BOOT-001

**Cieľ:** zistiť stav Fedora notebooku a existujúceho checkoutu bez zmeny systému. Otvor existujúci projekt v VS Code alebo terminal v koreňovom priečinku repozitára. Najprv preniesť schválené dokumenty do príslušných ciest alebo ich explicitne priložiť ako kontext; nič neprepisovať bez kontroly.

**Prompt:**

> Pracuj iba v lokálnom checkout-e projektu. Ide o BOOT-001 z docs/ROADMAP.md. Prečítaj AGENTS.md, relevantné časti docs/GDD.md a docs/TDD.md a over stav repozitára. Vykonaj iba read-only audit. Zisti Fedora/CPU/RAM/GPU, dostupnosť Vulkan/ovládačov, Git a Git LFS, Codex CLI, VS Code, Unity Hub, či je nainštalovaný Unity 6.7 LTS a potrebné build moduly, Java 25, Docker/Compose. Over, či checkout obsahuje existujúci projekt alebo iba dokumentáciu. Nevypisuj credentials, API kľúče, súkromné remote URL a celé environment variables. Nič neinštaluj, neupravuj, nepoužívaj sudo, commit, push ani merge. Ak nástroj chýba, uveď to. Výstup po slovensky: potvrdené verzie, chýbajúce komponenty, blokery, návrh ďalších krokov a čo potrebuje schválenie. Ukonči úlohu po audite.

**Akceptačné kritériá:** report založený na reálnom vzhliadnutí príkazov a súborov; žiadna inštalácia ani úprava; presné next steps. Následne schváliť BOOT-002/003 krok po kroku. Prípadný bootstrap commit až po výslovnom súhlase.

## 14. Dokumenty na vloženie do repozitára

- AGENTS.md → koreň checkoutu
- GDD.md → docs/GDD.md
- TDD.md → docs/TDD.md
- ROADMAP.md → docs/ROADMAP.md

Ak už súbor existuje, porovnať diff, neprepisovať rozpracované zmeny. Repozitár ani GitHub Issues neboli touto roadmapou automaticky vytvorené alebo zmenené.
