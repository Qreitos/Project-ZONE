# ADR-0002 — Photon Fusion 2 a Photon Voice 2

**Schválené vlastníkom** · návrh z 21. decembra 2026 · rozhodnutie zapísané 22. decembra 2026 · [Zadanie #10](https://github.com/Qreitos/Project-ZONE/issues/10)

## Rozhodnutie

Pre sieť používame **Photon Fusion 2** s oficiálnym dedikovaným Linux serverom
v režime `GameMode.Server` a klientmi v režime `GameMode.Client`.
Pre hlas sme zvolili **Photon Voice 2 s kodekom Opus**. Pokračujeme v existujúcom
projekte Unity 6.7 LTS. Herné pravidlá [GDD § 11.2](../GDD.md) ostávajú v platnosti.

Vlastník rozhodol o oboch technológiách pred dokončením všetkých skúšok.
Výber je záväzný pre [TDD](../TDD.md), [roadmapu](../ROADMAP.md)
a [pravidlá agentov](../../AGENTS.md). Konkrétne verzie SDK, platené služby
a nasadenie vyžadujú samostatné overenie a schválenie.

## Kontext a alternatívy

Pôvodný návrh počítal s FishNet Free a hlasom cez Opus a FishNet.
Pri rozhodnutí nebol v hlavnom projekte integrovaný žiadny sieťový balík.
Fusion umožňuje zachovať vlastnú autoritatívnu simuláciu a Voice ponúka
[integráciu s Fusion](https://doc.photonengine.com/voice/v2/getting-started/voice-for-fusion).
Výberom pred prvou implementáciou môžeme priamo overovať spoločnú reláciu,
pridelenie servera a oprávnenia hlasu. Pribúda závislosť od Photon Cloud,
cien oboch služieb a kompatibility balíkov s editorom.

Zvažovali sme aj zachovanie pôvodného riešenia a kombináciu Fusion so
samostatným prenosom hlasu. Návrat k alternatíve vyžaduje nové rozhodnutie
vlastníka a aktualizáciu ADR.

## Čo musí zostať zachované

Oficiálny dedikovaný Linux server prevádzkujeme sami. Ako jediný rozhoduje
o pohybe, boji, NPC, vlastníctve predmetov v expedícii, extrakcii a oprávneniach
na hlas. Hráči expedície nehostujú. Pri [Fusion v režime Server](https://doc.photonengine.com/fusion/v2/concepts-and-patterns/dedicated-server-overview)
potrebujeme popri vlastnom serveri aj Photon Cloud. Unity simulácia beží
na našom serveri.

Steam zostáva zdrojom identity. Quarkus overuje identitu, prideľuje expedície,
vydáva jednorazové lístky na vstup a opätovné pripojenie a spravuje perzistenciu
v PostgreSQL. Členstvo v miestnosti Photon samo osebe neoprávňuje hráča
na vstup do expedície ani na príjem hlasu.

## Stav overenia a kritériá

[NET-000, úloha #14](https://github.com/Qreitos/Project-ZONE/issues/14)
zostáva otvorená. [Lokálne výsledky](../engineering/NET-000.md) dokladajú
vývojové buildy, chod simulácie `Single` a testy kodeku a modelu oprávnení.
Import v Unity 6.7 hlási výnimku v editore Fusion a kolízie pri vytváraní
konfigurácie. Pred zaradením SDK do hry treba vyriešiť kompatibilitu,
zopakovať čistý import a overiť spracovanie zostavy `PhotonVoice.Fusion`.

Použijeme oddelenú vetvu, testovacie služby a syntetické dáta. Najprv
overíme dve pripojenia. Na skúšku hlasu pridáme neoprávneného poslucháča.
Pri každom scenári zaznamenáme verzie, platformy, vstupy, očakávaný
a skutočný výsledok a dôkaz. Chýbajúci prístup k službe alebo hardvéru
označíme ako neoverený.

Pred NET-001 overíme kompatibilitu SDK. V NET-001 overíme živé spojenie
so samostatným serverom. Pre chýbajúce
časti hry a backendu použijeme izolované testovacie adaptéry. Výsledok
s adaptérom vykážeme oddelene od skutočného pripojenia cez Steam a Quarkus.
Bez vlastného AppID ostáva overenie identity cez Steam otvorené. Produkčné
overenia z úloh AUTH-001 až AUTH-003, VOI-001 až VOI-004 a REL-001 tým
neuzavrieme. Testovacie adaptéry do vydania nepatria.

### Fusion 2

| ID | Očakávaný výsledok |
| --- | --- |
| F1 | Unity 6.7 LTS importuje vybrané SDK. Klienti na Linuxe a Windows sa pripoja k samostatnému Linux serveru v režime `GameMode.Server`. Oba buildy načítajú tú istú mapu aj pri odlišných indexoch scén. |
| F2 | Pri 30 Hz overíme predikciu pohybu, korekcie a počiatočnú interpoláciu dva tiky. Pri oneskorení, kolísaní a strate paketov server rozhodne o projektile a zásahu bez duplicitného poškodenia. Kompenzácia oneskorenia neprekročí 150 ms. |
| F3 | Pri prechode medzi zónami a zmene vzdialenosti klient dostáva iba povolené objekty a údaje. Overíme aj zánik viditeľnosti a vylúčenie údajov určených iba serveru. |
| F4 | Pred sprístupnením herného stavu overí pridelený server lístok cez interné API. Overíme väzbu na hráča, expedíciu, server a generáciu spojenia. Cudzí, expirovaný alebo už použitý lístok neotvorí ďalšie spojenie. Pri súbehu uspeje jediný vstup a opakovanie toho istého pokusu po výpadku nevytvorí druhú postavu. |
| F5 | Samostatný lístok na opätovné pripojenie nahradí pôvodné spojenie bez duplikácie výbavy. Overíme identitu prideleného servera, šifrovanie a integritu prenosu lístkov aj herných dát. |

### Voice 2

[Voice umožňuje klientovi meniť odber skupín](https://doc.photonengine.com/voice/v2/getting-started/recorder).
Pri každej zmene oprávnení preto porovnáme zoznam príjemcov určený serverom
s počítadlami syntetických zvukových rámcov **na vstupe do klienta pred
akýmkoľvek lokálnym filtrovaním**. Ak meranie nedokáže rozlíšiť nedoručenie
od lokálneho zahodenia, výsledok ostáva neoverený.
Neoprávnený klient musí dostať nula nových rámcov aj pri vlastnej voľbe
odberu a vypnutom stíšení. Oprávnený kontrolný klient musí prenos dostať.
Zvuk nenahrávame ani neprepisujeme. Do dôkazov patria iba anonymizované
merania bez obsahu zvuku a prístupových údajov.

| ID | Očakávaný výsledok |
| --- | --- |
| V1 | Samostatné lokálne PTT funguje do 25 m vrátane hranice. Tesne za ňou bez rádiového oprávnenia hlas nedorazí. Overíme aj tlmenie prekážkami a oddelenie povrchu od metra. |
| V2 | Rádiové PTT rešpektuje frekvenciu, stav zariadenia, dynamický dosah, rušenie a spotrebu batérie. Cudzí hráč so správne naladeným funkčným rádiom v dosahu môže odpočúvať. Členstvo v tíme samo nestačí. |
| V3 | Pri zmene frekvencie, strate rádia, vybití alebo infekcii AI sa pôvodný rádiový prenos zastaví. Lokálne oprávnenie sa posúdi nezávisle. Po definitívnej smrti alebo extrakcii neprejde hlas medzi hráčom a živými v žiadnom smere. |
| V4 | Hovor cez rádio počuť aj lokálne. Príjemca v oboch dosahoch počuje hlas iba raz. NPC reaguje na hluk pri hovoriacom aj bez ďalšieho ľudského poslucháča. |
| V5 | Hlasová identita je viazaná na overenú hernú reláciu. Server odmietne neoprávneného vysielača aj podvrhnutého adresáta. Hlas sa nedoručí do cudzej expedície. Šifrovanie a integritu hlasového prenosu overíme oddelene od Fusion. |
| V6 | Pri opätovnom pripojení ponecháme pôvodné hlasové spojenie otvorené. Od zmeny generácie nesmie odosielať ani dostať žiadne nové rámce. Nové spojenie smie vysielať aj prijímať až po novej autorizácii. Oneskorené rámce pôvodného kanála sa neprehrajú. |

### Výkon a prevádzka

Pri 4–6 a následne 12 hráčoch zaznamenáme čas tiku (p50, p95, p99), FPS, CPU, pamäť,
latenciu pohybu a hlasu, počet a veľkosť korekcií a prenosy na hráča.
Výsledky porovnáme s cieľmi [TDD, časti 3, 9 a 10](../TDD.md). Samostatne
vyčíslime hosting simulácie, backend, [Fusion](https://www.photonengine.com/fusion/pricing)
a [Voice](https://www.photonengine.com/voice/pricing) podľa nameranej prevádzky,
špičky súbežných pripojení a cien ku dňu merania. Zdokumentujeme aj správanie
pri nedostupnosti Photon Cloud a riziko závislosti od dodávateľa.

## Dôsledky pre vývoj

Výber technológií je uzavretý. Ďalšie úlohy nadväzujú na otvorené
skúšky NET-000. Pôvodné výsledky aj chýbajúce dôkazy evidujeme
osobitne pre Fusion a Voice.

| Overenie | Kde doplníme dôkaz |
| --- | --- |
| F1 | NET-000 rieši kompatibilitu SDK. NET-001 overí režim Server, klientov a spoločnú mapu. |
| F2 | NET-003, NET-005 a NET-007 overia pohyb, streľbu a správanie pri strate paketov. CMB-002 preverí historické zásahy a limit 150 ms. |
| F3 | NET-008 overí skutočne doručené údaje pri zmene vzdialenosti a zóny. |
| F4–F5 | RISK-003, AUTH-001 až AUTH-003, EXP-001 a REL-001 overia transport, identitu, vstup a opätovné pripojenie. |
| V1–V4 | RISK-002 a VOI-001 až VOI-004 overia hlas, zariadenia, herné pravidlá a reakcie NPC. |
| V5–V6 | VOI-001, VOI-004 a SEC-001 overia autorizáciu na vstupe do klienta, revokáciu a ochranu prenosu. |
| Výkon, prevádzka a výpadky | NET-007, QA-003, PERF-001 a REL-003 doložia merania a náklady pred verejným testom. |

Každá úloha musí preukázať vlastné kritériá. Ak nedokážeme vynútiť
oprávnenia ešte pred doručením hlasu alebo chrániť lístky a herné dáta,
dotknutá funkcia zostane zablokovaná. Verejný test vyžaduje úspešné
bezpečnostné overenie oboch služieb. Prípadnú zmenu architektúry predložíme
vlastníkovi s dôkazmi a možnosťami riešenia.
