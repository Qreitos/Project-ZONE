# ADR-0002 — Photon Fusion 2 a Photon Voice 2

**Návrh na overenie** · 21. decembra 2026 · [Zadanie #10](https://github.com/Qreitos/Project-ZONE/issues/10)

Pred NET-001 chceme v existujúcom projekte Unity samostatne vyhodnotiť
**Photon Fusion 2 v režime Server** a **Photon Voice 2**. Výsledok pre sieť
a výsledok pre hlas schváli vlastník osobitne. Prototyp zatiaľ neprebehol.

## Kontext a alternatívy

[TDD v častiach 5 a 9](../TDD.md) a [pravidlá agentov](../../AGENTS.md)
schvaľujú FishNet Free a prenos hlasu cez Opus a FishNet. Fusion je v TDD
záložný kandidát. Podľa dohody z 20. decembra ho chceme preveriť ako prvý.
V revízii `0c6ce3d` ešte v Unity nie je implementovaná ani jedna z možností.
Pravidlá komunikácie v [GDD, časť 11.2](../GDD.md) ostávajú rovnaké.

| Možnosť | Prínos a dôsledok |
| --- | --- |
| FishNet Free a Opus cez FishNet | Zachováme existujúci návrh. Integráciu hlasu a smerovanie podľa stavu hry zabezpečíme sami. |
| Fusion 2 a Voice 2 | Vyskúšame hotovú [integráciu hlasu s Fusion](https://doc.photonengine.com/voice/v2/getting-started/voice-for-fusion). Treba preukázať kontrolu príjemcov a vyčísliť prevádzku oboch služieb. |
| Fusion 2 a samostatný hlasový prenos | Ak uspeje iba Fusion, môžeme zachovať sieťový výsledok. Alternatívny prenos hlasu vyžaduje samostatný návrh, overenie a schválenie. |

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

## Navrhovaný prototyp pred NET-001

Po BOOT-006 navrhujeme samostatnú úlohu s pracovným označením NET-000.
Použijeme oddelenú vetvu, testovacie služby a syntetické dáta. Najprv
overíme dve pripojenia. Na skúšku hlasu pridáme neoprávneného poslucháča.
Pri každom scenári zaznamenáme verzie, platformy, vstupy, očakávaný
a skutočný výsledok a dôkaz. Chýbajúci prístup k službe alebo hardvéru
označíme ako neoverený.

Prototyp má overiť uskutočniteľnosť integrácie pred NET-001. Pre chýbajúce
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

## Rozhodnutie po prototype

Pri každej technológii uvedieme splnené, zlyhané a neoverené kritériá.
Kritické zlyhanie alebo chýbajúci dôkaz bráni odporúčaniu danej technológie.
Ak server nevynúti doručovanie hlasu, Voice 2 neodporučíme ani pri úspechu
Fusion. Ak Fusion nevyhovie, zostáva v platnosti FishNet a Opus cez FishNet.
Pokusné balíky ostanú v oddelenej vetve.

Vlastník dostane obe hodnotenia s meraniami a nákladmi pred začatím NET-001.
Až po jeho rozhodnutí zaznamenáme výsledok v ADR a podľa neho zosúladíme
TDD, pravidlá agentov, README a [roadmapu](../ROADMAP.md), najmä RISK-002,
NET-001, AUTH-003 a VOI-001. Samotné zaradenie tohto návrhu do repozitára
neschvaľuje integráciu SDK.
