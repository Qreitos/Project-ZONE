# Game Design Document

**Verzia:** 1.3 – spresnenie schválených komunikačných mechaník  
**Dátum:** 17.12.2026  
**Názov hry:** zatiaľ neurčený  
**Stav:** základná dizajnová dokumentácia schválená; živý dokument pre ďalší vývoj.

### Ako používať dokument

Schválené mechaniky definujú produktovú víziu. Sekcia 16.2 určuje rozsah MVP; ostatné funkcie zostávajú v dlhodobom pláne. Návrhy na schválenie a otvorené rozhodnutia nie sú záväzné špecifikácie. Konkrétne parametre, implementačné rozhodnutia a testovacie rozpočty budú dopracované pred implementáciou príslušných systémov v GDD, TDD alebo samostatných špecifikáciách.

## 1. Koncept

Originálna multiplayerová hardcore survival horror FPS s PvPvE expedíciami a perzistentnou výbavou. Hra sa odohráva vo fiktívnych postapokalyptických lokáciách inšpirovaných Slovenskom.

Dizajnovými inšpiráciami sú napätie, prežitie, atmosféra a riziko typické pre žánre survival a extraction shooter. Svet, lokácie, systémy, vizuálna identita a obsah budú originálne.

## 2. Potvrdené požiadavky

- Engine: Unity.
- Platforma: PC.
- Pohľad: first-person; 3D prostredie.
- Herný režim: multiplayer, PvP aj PvE.
- Hardcore survival s hororovým nádychom, s hlavným dôrazom na prežitie a atmosféru; PvP zostáva súčasťou PvPvE, ale nie je primárnym dizajnovým cieľom.
- Pred expedíciou si hráč vyberie výbavu v lobby.
- Hráč si vyberie expedíciu a pripojí sa na mapu.
- Počas expedície plní úlohy a zbiera predmety.
- Pri smrti hráč stratí výbavu z expedície s výnimkami podľa pravidiel chráneného kontajnera a poistenia.
- Svet je fiktívny, postapokalyptický a inšpirovaný Slovenskom.

## 3. Základná herná slučka

Príprava výbavy v lobby → výber expedície → vstup na mapu → prieskum, úlohy, PvP/PvE a získavanie predmetov → návrat alebo smrť → ďalšia expedícia.

**Schválené:** ukončenie pomocou dynamických extrakčných bodov. Presné pravidlá pripísania koristi, zlyhania extrakcie a vypršania času zostávajú otvorené.

### 3.1 Dynamické expedície (schválené)

- Expedície zatiaľ trvajú 60 minút v časovo obmedzených reláciách; za určitých podmienok je možné vstúpiť do už prebiehajúcej relácie.
- Podmienky na mape sa počas expedície postupne zhoršujú a vytvárajú tlak na návrat do bezpečia.
- Obtiažnosť postupu závisí od zvolenej lokácie, jej hrozieb a dostupných zdrojov.
- Podmienky neskorého vstupu, spawny a pravidlá dynamickej extrakcie sa ešte definujú. Skupiny do 4 hráčov a maximálna kapacita 12 sú schválené; v MVP začíname testami so 4–6 hráčmi.

### 3.2 Podzemný survival horror (schválené)

- Tmavé podzemné priestory majú výrazne hororovú atmosféru.
- NPC mutanti v podzemí sú strašidelnejší a nebezpečnejší ako povrchoví protivníci.
- Objavujú sa náhodné jumpscare situácie spôsobené NPC mutantmi.
- Hráč pred vstupom zvažuje, či má dostatok výbavy a spotrebných zdrojov potrebných na podzemnú výpravu aj návrat.
- Pravdepodobnosť získania vzácneho vybavenia je v podzemí vyššia; vzácna výbava poskytuje praktické výhody pri expedíciách.
- Horor má ovplyvňovať rozhodovanie, prieskum a spotrebu zdrojov, nie iba vizuálny štýl.

### 3.3 Návrhy na schválenie

- Štyri orientačné stupne lokácií: povrchové, nebezpečné, podzemné a utajené hlboké komplexy.
- Podzemné hrozby môžu pracovať so svetlom, zvukom, obmedzenou orientáciou a nepredvídateľným pohybom mutantov.
- Jumpscare situácie majú vychádzať zo skutočnej hernej situácie, nie z umelo vynúteného neodvratného poškodenia.
- Podzemie poskytuje vyššiu potenciálnu odmenu, nie garanciu vzácneho nálezu.
- Návrh vzácnych predmetov má zahŕňať užitočné situačné výhody, aby sa obmedzila neprekonateľná výhoda bohatších hráčov v PvP.

### 3.4 Extrakcia a strata výbavy (schválené)

- Extrakčné body sú dynamické; ich dostupnosť sa môže meniť a niektoré môžu vyžadovať splnenie podmienok.
- Pri smrti hráč stratí výbavu s výnimkami podľa chráneného kontajnera a poistenia.
- Chránený kontajner umožní zachovať oprávnené predmety aj po smrti.
- Poistenie poskytne možnosť získať určitú výbavu naspäť po jej strate.
- Kapacita kontajnera, povolené predmety, podmienky poistenia, návrat výbavy, náklady a čas návratu zostávajú otvorené.
- Pravidlá po vypršaní limitu 60 minút, núdzová extrakcia a samostatné extrakčné body podzemia zostávajú otvorené.

### 3.5 Radiačné emisie (schválené)

- Expedície zahŕňajú dynamické radiačné emisie.
- Počas emisie musí hráč vyhľadať vhodný vnútorný úkryt a udalosť prečkať.
- Emisie menia polohu anomálií a artefaktov na mape.
- Presný počet, trvanie, načasovanie, varovanie, definícia bezpečného úkrytu, poškodenie a pravidlá presunu anomálií a artefaktov zostávajú otvorené.

### 3.6 Návrhy na schválenie

- Emisia pozostáva z varovnej fázy, aktívnej emisie a doznievania s novým rozložením anomálií a artefaktov.
- Varovanie má poskytnúť dostatočný čas na rozhodnutie o úkryte.
- Zmena rozloženia nemá vytvárať neodvratné nebezpečenstvo priamo na pozícii hráča alebo v platnom úkryte; meniť iba artefakty, ktoré nie sú vo vlastníctve hráča.
- Zhoršovanie podmienok môže ovplyvňovať mutantov, viditeľnosť, radiáciu, extrakčné body a aktivitu AI.
- Konkrétne parametre emisií a nové rozloženie musia byť spoločné pre všetkých hráčov v relácii.

## 4. Dizajnové piliere

**Schválený hlavný dôraz:** survival a atmosféra.

**Navrhované doplňujúce piliere:**

1. Každá expedícia predstavuje merateľné riziko straty výbavy a príležitosť na zisk.
2. Prieskum a prežitie sú významné aj bez priameho boja s inými hráčmi.
3. Svet poskytuje silnú lokálnu identitu prostredníctvom slovenskej krajiny, architektúry a fiktívnej histórie.
4. Výsledok závisí od rozhodovania hráča, jeho prípravy a schopnosti reagovať na situáciu.
5. Expedícia má byť napínavá aj bez stretnutia s iným hráčom. PvP vytvára neistotu, nie povinnosť bojovať.

## 5. Herný svet a príbeh

### 5.1 Katastrofa a prostredie (schválené)

- Hra sa odohráva v budúcnosti vo fiktívnych lokáciách inšpirovaných Slovenskom.
- Umelá inteligencia ovládla elektronické systémy a spustila jadrovú katastrofu, ktorá spôsobila takmer úplné vyhynutie ľudstva.
- Na povrchu sa nachádzajú mutanti a anomálie.
- Existujú tajné podzemné lokácie; hráči postupne odhaľujú ich priestory a históriu.
- Konkrétny rok, čas od katastrofy, pôvod mutantov a anomálií, motivácia AI a frakcie zostávajú otvorené.

### 5.2 Obnova digitálnej infraštruktúry (schválené)

Príbehovým cieľom je zber dôležitých technologických komponentov umožňujúcich opätovné vybudovanie virtuálnej infraštruktúry ľudstva. Tá musí byť izolovaná od pôvodnej siete pod kontrolou AI.

- Hráči zbierajú napríklad súčiastky pre rádiové stanice.
- Nová komunikačná sieť je dizajnovo inšpirovaná MeshCore zariadeniami.
- Pripojenie do siete predstavuje nebezpečenstvo odhalenia AI; presné pravidlá odhalenia a rozdiel medzi rizikami starej a novej siete sa ešte navrhnú.
- Technologický progres je spojený s prieskumom a získavaním zdrojov.

### 5.3 Motivácia a vzácne nálezy (schválené)

- Hráči nakupujú a vyhľadávajú vybavenie a zdroje potrebné na prežitie v zóne.
- Hra obsahuje systém vzácnych nálezov poskytujúci uspokojenie zo získania hodnotného či výnimočného predmetu a motiváciu na ďalšie expedície.
- Konkrétne rarity, distribúcia, využitie predmetov, obchodovanie a podmienky získania zostávajú otvorené.

### 5.4 Doplnkové návrhy na schválenie

- Staré zariadenia môžu poskytovať cenné dáta za cenu rastúceho rizika odhalenia.
- Podzemný prieskum môže byť odomykaný stopami v dokumentoch, záznamoch, mapách a rádiových správach; tajomstvá sa majú odhaľovať aj environmentálnym rozprávaním.
- Vzácne nálezy môžu mať odlišnú hodnotu: praktickú, obchodnú, príbehovú alebo technologickú.
- Odmeňovať zvedavosť, prípravu, výzvu a prieskum; neviazať vzácnosť iba na náhodné opakovanie expedícií.

## 6. Hráč a pohyb

### 6.1 Charakter pohybu (schválené)

Realistický taktický štýl: fyzicky uveriteľný pohyb, zohľadňujúci hmotnosť výbavy, staminu a dôsledky zranení, pri zachovaní responzívneho ovládania.

### 6.2 Pohybové mechaniky (schválené)

- Chôdza, beh a šprint.
- Prikrčenie a ľahnutie.
- Vykláňanie do strán.
- Preliezanie prekážok.
- Skákanie.
- Lezenie po rebríkoch.
- Plávanie.
- Stamina.
- Vplyv hmotnosti výbavy na pohyb.
- Vplyv zranení na pohyb.

Postupne nastaviteľná rýchlosť chôdze, šmyk a zadržiavanie dychu neboli zvolené v tomto kroku; nezaraďujú sa medzi schválené mechaniky.

#### Ovládanie pohybu na klávesnici

| Kláves | Akcia |
| --- | --- |
| `W` / `S` | Pohyb dopredu / dozadu |
| `A` / `D` | Pohyb doľava / doprava |
| `Caps Lock` | Každé stlačenie prepne medzi chôdzou a behom. |
| `Shift` | Počas držania pri pohybe šprint. Po uvoľnení sa hráč vráti k zvolenej chôdzi alebo behu. |
| `C` | Stlačením sa hráč prikrčí. Kláves nemusí držať. |
| `Z` | Stlačením si hráč ľahne. Kláves nemusí držať. |
| `Q` / `E` | Počas držania vyklonenie doľava / doprava. Po uvoľnení návrat do stredu. |

Predvoleným tempom pohybu v stoji je **chôdza**.

### 6.3 Návrhy na schválenie

- Hlučnosť pohybu sa môže odvíjať od povrchu, rýchlosti, postoja a výbavy, a ovplyvňovať reakcie hráčov aj NPC.
- Stamina môže obmedzovať fyzicky náročné akcie; hmotnosť môže ovplyvňovať rýchlosť, spotrebu a obnovu staminy.
- Zranenia môžu ovplyvňovať konkrétne schopnosti postavy, napríklad beh a preliezanie.
- Pohyb má podporovať rozhodovanie medzi rýchlosťou, hlukom, bezpečnosťou a rezervou zdrojov.
- Nastavenie pohybových rýchlostí, zrýchlenia, hmotnostných limitov, nákladov staminy, kamery a pravidiel pohybu vo vode bude predmetom testovania.
- Odporúčaný postup prototypovania: základný FPS pohyb, postoje, stamina a sieťová synchronizácia; následne rozšírené pohybové mechaniky a vplyvy výbavy/zranení.

## 7. Bojový systém

### 7.1 Charakter boja (schválené)

Hardcore taktický boj s nebezpečnými zásahmi, významom ochranného vybavenia a dôrazom na premyslené rozhodovanie. Boj podporuje survival a atmosféru; vyhnutie sa konfliktu má byť životaschopná možnosť.

### 7.2 Bojové mechaniky (schválené)

- Projektilová balistika.
- Spätný ráz a pohyb zbrane.
- Fyzické zásobníky a munícia.
- Kontrola množstva munície.
- Rôzne typy munície.
- Penetrácia materiálov.
- Poruchy a opotrebenie zbraní.
- Modifikácia zbraní.
- Boj zblízka.
- Granáty.
- Hlučnosť streľby ovplyvňujúca NPC.
- Poškodenie ochranného vybavenia.
- Munícia v komore zbrane.
- Paľba cez optiku a mechanické mieridlá.
- Možnosť opravy a čistenia zbraní.

### 7.3 Zdravie a poškodenie (schválené)

- Samostatné časti tela s vlastným zdravím, zraneniami a funkčnými následkami.
- Zranenia ovplyvňujú schopnosti hráča vrátane pohybu, v súlade so schváleným systémom pohybu.
- Presný počet zón, hodnoty zdravia, podmienky smrti, typy zranení, liečenie a následky medzi expedíciami budú určené v ďalšom kroku.

### 7.4 Návrhy na schválenie

- Oddeliť herný stav zbrane, zásobníka, munície a ochranného vybavenia; ich stav a účinky majú byť čitateľné pre hráča bez zbytočnej administratívy.
- Vzácna výbava poskytuje situačnú výhodu, nie garantované víťazstvo.
- Výstrel predstavuje herné riziko aj mimo PvP, keďže môže ovplyvniť aktivitu NPC.
- Navrhnúť herné kategórie munície, ochrany a povrchov ako vyvažovateľné dátové definície, bez nutnosti reprodukovať konkrétne reálne technické parametre.
- Na prvý prototyp prioritizovať základnú streľbu, zásah, zásobník, zdravie a zvuk; rozšírené mechaniky pridávať postupne.

## 8. Survival a zdravotný stav

### 8.1 Základné potreby (schválené)

- Hlad, smäd, únava a telesná teplota.
- Tieto stavy vyžadujú prípravu, zásoby a rozhodovanie počas expedície.

### 8.2 Zdravotné komplikácie (schválené)

- Ľahké a silné krvácanie.
- Bolesť.
- Otrava jedlom.
- Otrava toxickými látkami.
- Akumulácia radiácie a radiačná choroba.

### 8.3 Environmentálne mechaniky (schválené)

- Toxický vzduch.
- Ochranné masky a výmena filtrov.
- Vplyv počasia.
- Premočenie oblečenia.

### 8.4 Psychologický stav (schválené)

- Stres a strach.
- Zrýchlený tep a dýchanie.
- Sluchové a vizuálne efekty strachu.
- Halucinácie.

### 8.5 Obnova zdravia (schválené)

Medzi expedíciami sa zdravotný stav hráča automaticky obnovuje. Nevzniká povinnosť liečiť pretrvávajúce zranenia v lobby. Automatická obnova zdravotného stavu neznamená obnovu stratenej výbavy, spotrebovaných predmetov ani opravu poškodeného vybavenia.

Spánok, kvalita jedla a vody ako samostatný systém, zlomeniny, infekcie, popáleniny, otras mozgu, bezvedomie, nedostatok kyslíka a penalizácie schopností podľa psychického stavu neboli zvolené v tomto kroku; nezaraďujú sa medzi schválené mechaniky. Otrava jedlom zostáva samostatnou schválenou mechanikou.

### 8.6 Návrhy na schválenie

- Základné potreby majú motivovať k príprave a vyhľadávaniu zásob bez príliš častej rutiny; tempo prispôsobiť 60-minútovým expedíciám.
- Stamina, únava, hmotnosť a teplota majú jasne odlišné účely a čitateľné dôsledky.
- Počasie a mokré oblečenie môžu ovplyvňovať telesnú teplotu.
- Filter masky je spotrebný zdroj; jeho stav má byť zrozumiteľný hráčovi.
- Halucinácie majú vychádzať z herného stavu postavy a byť prezentované prevažne audiovizuálne; nezaobchádzať s nimi ako so skutočnými serverovými entitami spôsobujúcimi poškodenie.
- Liečenie v expedícii má byť zrozumiteľné, viazané na typ zdravotného stavu a dostupné zdroje; konkrétne herné predmety, účinky, pravidlá liečenia a prahy sa ešte stanovia.

## 9. Inventár, výbava a loot

### 9.1 Model inventára (schválené)

- Kombinovaný inventár: mriežka s obmedzenou kapacitou kontajnerov, predmetmi rôznych rozmerov a hmotností a možnosťou otáčania predmetov.
- Hmotnosť prenášanej výbavy ovplyvňuje pohyb, v súlade so schválenou mechanikou postavy.
- Rozlišovať perzistentný sklad v lobby, vybavené predmety postavy a prenášané predmety v expedícii.

### 9.2 Sloty výbavy (schválené)

Oblečenie a ochrana:
- Pokrývka hlavy.
- Plynová maska.
- Ochranné okuliare.
- Bunda alebo vrchný odev.
- Nohavice.
- Obuv.
- Rukavice.
- Nepriestrelná ochrana.
- Taktická vesta.
- Batoh.

Zbrane:
- Primárna zbraň.
- Sekundárna zbraň.
- Pištoľ.

Elektronika:
- Rádiové zariadenie.
- Detektor anomálií.
- Detektor radiácie.

Špeciálne kontajnery:
- Chránený kontajner.
- Samostatný kontajner na artefakty.

Samostatný slot na ochranu sluchu a zbraň na boj zblízka neboli v tomto kroku zvolené; schválená mechanika boja zblízka zostáva zachovaná bez určeného samostatného slotu.

### 9.3 Rozmiestnenie lootu (schválené)

- Kombinácia logického umiestnenia a náhodného generovania podľa typu a nebezpečnosti lokácie.
- Podzemné komplexy majú vyššiu pravdepodobnosť vzácnej výbavy v súlade s pravidlami expedícií.
- Po radiačných emisiách sa menia polohy anomálií a artefaktov podľa schváleného modelu.

### 9.4 Vzácnosť (schválené)

- Aktualizované rozhodnutie: vzácne predmety majú farebné označenie vzácnosti v popise predmetu. Toto nahrádza pôvodnú voľbu úplne skrytej vzácnosti. Nie je tým schválené farebné zvýrazňovanie predmetov priamo vo svete ani presný počet stupňov rarít.
- Hráči spoznávajú hodnotu predmetov podľa funkcie, dostupnosti, potenciálneho využitia, znalosti sveta a obchodnej ceny.
- Návrh lootu podporuje pocit odmeny zo vzácneho nálezu a motiváciu na opakované expedície.

### 9.5 Návrhy na schválenie

- Rozlišovať definíciu predmetu od jeho inštancie; stav, poškodenie a vlastníctvo konkrétneho predmetu ostávajú individuálne.
- Typy kontajnerov môžu obmedzovať povolené kategórie predmetov. Špeciálny kontajner na artefakty má samostatné pravidlá; jeho obsah nie je automaticky chránený pri smrti.
- Vzácne predmety majú mať praktické, príbehové, technologické alebo obchodné využitie.
- Loot sa generuje predovšetkým podľa kontextu lokácie: medikamenty v zdravotníckych priestoroch, súčiastky v dielňach a technologické komponenty v technických priestoroch.
- Presné rozmery mriežky, kapacity, vnorovanie kontajnerov, rýchle sloty, prehľadávanie, limity stackovania, pravidlá chráneného kontajnera a artefaktového kontajnera a parametre poistenia sa ešte definujú.

## 10. PvE a správanie NPC

### 10.1 Kategórie protivníkov (schválené)

- Povrchové mutanty.
- Podzemné mutanty: strašidelnejšie a nebezpečnejšie, podporujú survival horror.
- Nepriateľské ľudské NPC.
- Unikátni bossovia.

Nezmutované divoké zvieratá, neutrálne a priateľské ľudské NPC, robotické jednotky a prieskumné drony neboli zvolené v tomto kroku. Príbehová nepriateľská AI a jej reakcie na elektronické zariadenia ostávajú schválené; konkrétne prejavy reakcie sa ešte definujú, bez automatického zavedenia robotických NPC. Obchod v lobby zostáva schválenou funkcionalitou, jeho forma sa ešte stanoví.

### 10.2 Správanie NPC (schválené)

- Reakcie na zvuk a svetlo.
- Zrak a obmedzené zorné pole.
- Skupinové správanie mutantov.
- Vzájomné konflikty NPC.
- Vyhľadávanie úkrytu.
- Útek pri ohrození.
- Hliadkovanie a pohyb po lokácii.
- Prenasledovanie hráča.
- Reakcie na radiačné emisie.
- Náhodné hororové stretnutia.
- Reakcie AI na elektronické zariadenia.
- Zmeny aktivity podľa dennej doby.
- Dynamická migrácia mutantov.

### 10.3 Rozmiestnenie a ekosystém (schválené)

Kombinácia prirodzených oblastí výskytu, hliadok a dynamických stretnutí. NPC sa môžu navzájom stretávať a vstupovať do konfliktov aj bez priamej účasti hráča. Nie všetky kategórie NPC musia využívať všetky schválené vzorce správania.

### 10.4 Návrhy na schválenie

- Rozlíšiť prirodzené oblasti výskytu, dynamické presuny a výnimočné stretnutia; populácie nemajú pôsobiť ako nekonečné zdroje nepriateľov priamo pri hráčovi.
- Povrchové a podzemné mutanty odlišovať nielen zdravím, ale najmä spôsobom vnímania a správania.
- Bossovia majú mať vlastnú identitu, prepojenie s lokalitou a odmeny; ich výskyt a presné pravidlá získania koristi zostávajú otvorené.
- Hororové stretnutia vyplývajú zo správania NPC a prostredia a majú hráčovi ponechať možnosť reakcie.
- Celý autoritatívny stav NPC, ich boj a loot spravuje herný server; detailná implementácia patrí do TDD.
- Presné druhy mutantov, frakcie nepriateľských ľudí, parametre vnímania, populácie, podmienky bossov, cyklus dennej doby a reakcie na emisie budú samostatné dizajnové rozhodnutia.

## 11. PvP, multiplayer, komunikácia a elektronika

### 11.1 Pravidlá relácie (schválené)

- Skupiny do 4 hráčov.
- Maximálne 12 hráčov na mape; sólo hráči a skupiny vstupujú na spoločné servery.
- Hráči vstupujú iba na oficiálne herné servery prevádzkované tvorcom hry. Vlastné hráčske a komunitné servery boli zrušené z rozsahu hry. Súkromný úkryt v lobby zostáva zachovaný.
- Friendly fire je zapnutý.
- PvP je možné kdekoľvek počas expedície.
- Dočasná spolupráca cudzích hráčov.
- Lootovanie porazených hráčov.
- Opätovné pripojenie po strate spojenia.
- Tímová aj individuálna extrakcia zo skupiny.
- Možnosť oživenia spoluhráča pred jeho definitívnou smrťou. Konkrétne podmienky zranenia, času na pomoc a potrebných zdrojov zostávajú otvorené; samostatný všeobecný systém bezvedomia nebol schválený.

### 11.2 Komunikačné kanály (schválené)

- Lokálny textový chat.
- Lokálny hlasový chat (proximity voice).
- Rádiový hlasový chat pre tímovú komunikáciu; vyžaduje funkčnú vysielačku naladenú na príslušnú hernú frekvenciu.
- Lokálny textový a hlasový chat aj rádiový hlasový chat patria už do MVP v základnej podobe.
- Pri rádiovej komunikácii sa overuje funkčný stav hernej vysielačky a naladenie frekvencie; odstavená vysielačka neumožňuje rádiovú komunikáciu. Lokálny hlasový chat ostáva dostupný nezávisle od elektroniky, ak to herný stav postavy dovoľuje.
- Samostatné Push-to-Talk pre lokálny hlas a rádio; lokálny hlas má maximálny dosah 25 m a tlmenie prekážkami. Rádio má dynamický dosah podľa typu vysielačky a prostredia, používa batérie so spotrebou a zvukové efekty. Rovnakú frekvenciu môže naladiť aj cudzí hráč a odpočúvať komunikáciu, ak je v dosahu. Rádiový signál môže byť rušený, infekcia AI zariadenie odstaví. Rádiový hovor počujú aj hráči v okolí hovoriaceho pri lokálnom dosahu; NPC reagujú na hlas ako na herný zvuk. Po definitívnej smrti alebo extrakcii je komunikácia so živými hráčmi cez herný chat zakázaná. Presné parametre rádií, rušenia, batérií a hlasových reakcií NPC sa vybalansujú.

### 11.3 Herné hackovanie, odhalenie AI a elektronika (schválené)

- V hernom svete môžu byť stanice, ktoré po úspešnom hernom hacknutí odhalia používané rádiové frekvencie.
- Hackovanie elektronického systému predstavuje riziko odhalenia hráča nepriateľskou AI.
- AI môže v reakcii zaútočiť alebo infikovať herné elektronické zariadenia a vyradiť ich z prevádzky, napríklad vysielačku alebo PDA.
- PDA obsahuje elektronickú mapu a/alebo kompas; presná výbava a podoba rozhrania zostáva otvorená.
- Papierová mapa a klasický kompas sú dostupné ako analógové predmety použiteľné pri odstavení elektronických systémov.
- Ide o fiktívne herné mechaniky a simulované frekvencie, nie o prístup k reálnym sieťam, zariadeniam alebo komunikácii mimo hernej relácie.

### 11.4 Návrhy na schválenie

- Elektronika ponúka pohodlie a funkčnosť za cenu zraniteľnosti; analógové pomôcky ostávajú užitočné počas celej hry.
- Reakcie AI majú byť čitateľné a odstupňované; presná pravdepodobnosť detekcie, následky, oprava a trvanie výpadku ostávajú otvorené.
- Po výpadku rádia zostáva možnosť lokálnej komunikácie (ak herný stav postavy dovoľuje).
- Skupinová príslušnosť nemá automaticky rušiť friendly fire; oživenie nesmie obchádzať definitívnu smrť ani pravidlá straty výbavy.
- Návrh pravidiel odpojenia má brániť zneužitiu odchodu zo servera na vyhnutie sa následkom; presný model zatiaľ neurčený.
- Zaviesť užívateľské ovládanie hlasitosti, stlmenie, blokovanie a nahlasovanie zneužitia komunikácie; detaily budú súčasťou návrhu UI a bezpečnosti.

## 12. Ekonomika a dlhodobý progres

### 12.1 Individuálny technologický a príbehový progres (schválené)

- Každý hráč má svoj individuálny príbehový a technologický progres.
- Počiatočný hlavný príbeh pozostáva z budovania novej nezávislej siete.
- Progres budovania siete a splnenie príslušných misií postupne odomykajú ďalšie mapy a expedície.
- Ak chce skupina hrať na novej mape, musí ju mať odomknutú každý zúčastnený hráč. Hráč s už odomknutou mapou môže pomôcť spoluhráčovi splniť odomykaciu misiu; samotné členstvo v skupine neodomkne mapu.
- Spoločné komunitné projekty sú tiež schválené, ale nenahrádzajú individuálne podmienky príbehového a technologického progresu; ich presné ciele a odmeny ostávajú otvorené.

### 12.2 Ekonomika a obchodovanie (schválené)

- Kombinácia hernej meny a výmenného obchodu.
- Herní obchodníci v lobby a priame obchodovanie medzi hráčmi.
- Spoločné obchodné trhovisko nebolo zvolené v tomto kroku.
- Konkrétna mena, ceny, pravidlá zmien cien, spôsob realizácie priameho obchodu, povolené predmety, poplatky a ochrana ekonomiky sa ešte navrhnú.

### 12.3 Mechaniky dlhodobého progresu (schválené)

- Hlavné príbehové úlohy.
- Vedľajšie úlohy.
- Opakovateľné kontrakty.
- Reputácia u obchodníkov alebo frakcií.
- Odomykanie nových lokácií.
- Výskum artefaktov.
- Budovanie komunikačných uzlov.
- Vylepšovanie vlastného úkrytu.
- Výroba predmetov (crafting).
- Zbieranie unikátnych predmetov.
- Spoločné komunitné projekty.

Rozvoj schopností postavy ako samostatný skill systém nebol zvolený v tomto kroku.

### 12.4 Návrhy na schválenie

- Sieťové uzly a kľúčové príbehové komponenty sú prirodzeným dôvodom na prieskum a odomykanie nových expedícií.
- Príbehové podmienky odomknutia sa overujú individuálne, aby skupina nemohla preskočiť misie; spôsob zdieľania predmetov a započítania spoločných cieľov ostáva otvorený.
- Skúsení hráči môžu dostať primeranú neexkluzívnu odmenu za pomoc so staršou misiou; odmena sa nemá dať neobmedzene zneužívať.
- Technologický progres pridáva prístup a funkcionalitu, nie nekontrolovaný rast bojovej sily.
- Farebné označenie v popise vzácneho predmetu má hráčovi zrozumiteľne komunikovať mimoriadnosť nálezu, nielen jeho cenu.
- Priamy obchod má byť serverovo overená a atómová výmena, aby sa predišlo duplikácii či strate predmetov pri zlyhaní; implementácia patrí do TDD.

## 13. Lobby a úkryt

### 13.1 Forma a prístup (schválené)

- Klasické 2D lobby s menu pre prípravu expedície, správu výbavy, obchodovanie, úlohy a progres.
- Súkromný úkryt pre jeho vlastníka; nezavádza sa zdieľaný ani návštevný úkryt.
- Voľný pohyb po interaktívnom 3D úkryte nebol zvolený. Strelnica je schválený modul na testovanie hernej výbavy; forma jej spustenia a implementácia zostávajú otvorené.

### 13.2 Moduly úkrytu (schválené)

- Sklad výbavy.
- Dielňa a crafting.
- Komunikačné centrum.
- Strelnica na testovanie hernej výbavy.

Výskumné laboratórium ako samostatný modul, energetický modul, obytná časť, kuchyňa, samostatná zbrojárska dielňa a výstava artefaktov/trofejí neboli zvolené v tomto kroku. Schválený výskum artefaktov, údržba zbraní a zbieranie unikátnych predmetov zostávajú súčasťou dizajnu; ich prístup cez funkcie lobby sa ešte určí.

### 13.3 Vylepšovanie (schválené)

Vylepšenia úkrytu využívajú získané zdroje, hernú menu a splnené podmienky. Voľná výstavba, rozmiestňovanie objektov a samostatná personalizácia neboli zvolené.

### 13.4 Návrhy na schválenie

- Hlavné funkcie 2D lobby: výbava a sklad, obchodníci, úlohy, úkryt a moduly, výber expedície, správa skupiny, nastavenia.
- Komunikačné centrum môže zobrazovať individuálnu obnovovanú sieť, požiadavky ďalšieho uzla a odomykacie misie.
- Sklad sprístupňuje uložené predmety a zostavenie výbavy; dielňa crafting a prípadne údržbu.
- Strelnica môže byť samostatná krátka súkromná 3D testovacia scéna spustená z 2D menu, oddelená od produkčnej expedície. Pravidlá spotreby munície a opotrebenia, použité loadouty a výstup testu ostávajú otvorené.
- Jednoduchá štruktúra menu a originálny vizuálny štýl; nepreberať rozloženie existujúcej hry.
- Presné úrovne modulov, požiadavky, náklady, trvanie vylepšovania, kapacity a používateľské rozhranie sa ešte navrhnú.

## 14. Vizuálny štýl, zvuk a HUD

### 14.1 Vizuálny štýl a výkon (schválené)

- Realistický atmosférický vizuál, s dôrazom na pocit zo sveta a vierohodné prostredie.
- S.T.A.L.K.E.R. GAMMA je atmosférická referencia; hra má originálne lokácie, rozhranie, modely, materiály a vizuálnu identitu.
- Rôzne ročné obdobia podľa máp, nie dynamická zmena ročných období v jednej mape.
- Dobrá optimalizácia aj pre staršie grafické karty; výkon a atmosféra majú prednosť pred maximalizáciou grafických detailov.
- Konkrétne minimálne hardvérové požiadavky, cieľové FPS, rozlíšenie, grafické presety, kvalita shaderov a technické rozpočty budú určené v TDD a overené meraniami.

### 14.2 Audiovizuálne mechaniky (schválené)

- Dynamický cyklus dňa a noci.
- Dynamické počasie, dážď a búrky.
- Objemová hmla, tmavé interiéry, interaktívne zdroje svetla.
- Viditeľné opotrebenie výbavy.
- Priestorový zvuk.
- Tlmenie zvuku stenami a prekážkami.
- Rozdielne zvuky povrchov pri chôdzi.
- Dynamické ambientné zvuky.
- Zvukové a vizuálne prejavy radiácie.
- Nastaviteľná intenzita hororových efektov.
- Ambientná atmosféra s minimom hudby počas expedícií.

### 14.3 Minimalistický HUD a herné okuliare (schválené)

- Základný HUD je minimalistický.
- Hráč postupom hrou môže získať okuliare so zabudovaným HUD, ktoré poskytujú pohodlnejší prístup k informáciám.
- HUD v okuliaroch je funkciou elektronickej výbavy. Pri jej infikovaní nepriateľskou AI bude odstavený.
- Po výpadku sa hráč musí spoliehať na klasické spôsoby získavania informácií: papierovú mapu, klasický kompas a kontrolu munície v zásobníku.
- Zdravotný stav postavy je dostupný aj v samostatnom okne mimo elektronického HUD. Toto okno je nezávislé od funkčnosti okuliarov.
- Presný obsah HUD v okuliaroch, pravidlá získania a obnovy zariadenia ostávajú otvorené.

### 14.4 Návrhy na schválenie

- Grafické efekty, tiene, hmla a detailnosť majú byť škálovateľné cez presety; optimalizovať čas snímky priebežne.
- Komfort a čitateľnosť UI: dostupnosť základných ovládacích prvkov, nastavení, údajov o zdraví a prístupnosti nesmie závisieť od herného stavu elektroniky.
- Nastaviteľná intenzita hororových efektov môže znížiť intenzitu zábleskov, hlasitosť či pohyb kamery bez odstránenia skutočných indikátorov herných hrozieb.
- Informačné výhody HUD majú dopĺňať analógové metódy, nie vytvárať povinnú nenahraditeľnú výhodu.
- Navrhnúť samostatné nastavenia hlasitosti prostredia, komunikácie, hudby a efektov.

## 15. Prvá mapa – Zabudnuté mesto

### 15.1 Schválené

- Názov: Zabudnuté mesto.
- Rozloha: 0,25 km² (250 000 m²; približne 500 × 500 m pri štvorcovom pôdoryse).
- Fiktívne mestské prostredie inšpirované Slovenskom; paneláky, obchody a stanica metra s podzemnou časťou.
- Metro je zámerná humorná narážka na neexistenciu metra na Slovensku v súčasnosti, zakomponovaná do budúceho fiktívneho sveta.

### 15.2 Návrhy na schválenie a testovanie

- Povrch: sídlisko, prístupné vybrané byty, obchody, vnútrobloky a ulice. Nie všetky budovy a poschodia musia byť prístupné v prvej verzii.
- Podzemie: jedna stanica metra, nástupište, krátky tunel a servisné priestory; vyššie riziko, tma, nebezpečnejší mutant a potenciálne vzácnejší loot. Ďalšie priestory možno rozšíriť neskôr.
- Prvá príbehová úloha: nájsť a úspešne extrahovať súčiastku na vybudovanie komunikačného uzla. Druhá mapa v MVP nemusí byť hrateľná; postačí overenie individuálneho odomknutia v údajoch hráča.
- Schválený plán testovania: začať so 4–6 hráčmi a neskôr overiť cieľovú maximálnu kapacitu 12 podľa napätia, frekvencie PvP, výkonu a priechodnosti.
- Presný pôdorys, sezóna, prístupné budovy, pozície extrakcií a veľkosť podzemia zostávajú otvorené.

## 16. Vývojové míľniky a schválený rozsah MVP

### 16.1 Technický prototyp (navrhovaný postup)

- Jednoduchá greybox scéna vrátane povrchu a krátkeho podzemia.
- Dvaja sieťoví klienti a autoritatívny server; overenie pohybu, základnej streľby, zásahov, smrti a zdvihnutia jedného predmetu.
- Jednoduchá extrakcia, aby sa dalo overiť ukončenie relácie; test medzi Linuxom a Windows podľa možností.
- Cieľ: stabilná synchronizácia a konzistentný stav predmetov, nie finálna grafika.

### 16.2 Schválený rozsah MVP

Rozsah mechaník bol schválený vrátane doplnenia lokálnej hlasovej a rádiovej komunikácie. Grafika: greybox s postupným pridávaním grafiky. Nižšie uvedené počty typov obsahu a technické detaily sú východiskové návrhy, nie finálne balančné hodnoty.

- Jedna kompaktná mapa Zabudnuté mesto; 4–6 hráčov na prvé playtesty, skupiny do 4, následná validácia cieľovej kapacity 12. PvPvE a friendly fire.
- 2D lobby, jednoduchý trvalý sklad, výber výbavy, spustenie expedície a uloženie výsledku.
- Základný taktický pohyb zahŕňa chôdzu, beh, šprint, prikrčenie, ľahnutie, vykláňanie do strán a staminu.
- Dve zbrane, jednoduchá projektilová balistika, spätný ráz, zásobníky, kontrola munície, poškodenie a základné liečenie.
- Zjednodušený kombinovaný inventár s mriežkou a hmotnosťou, vybrané sloty, loot a chránený kontajner. Smrť spôsobuje stratu nechránených predmetov; poistenie sa dopracuje po základnom fungovaní ekonomiky.
- Základný hlad, smäd, krvácanie a radiácia. Automatická obnova zdravia medzi expedíciami.
- Jeden povrchový druh mutanta a jeden nebezpečnejší podzemný druh; reakcie na zvuk a zrak.
- Dynamicky vyberané extrakčné body, expedícia s konfigurovateľným 60-minútovým limitom (kratšia pre vývojové testy), postupné zhoršovanie podmienok, jedna radiačná emisia so shelter mechanikou a zmenou rozloženia anomálií/artefaktov na serveri.
- Logicky a náhodne rozmiestnený loot, bežné zdroje, jeden vzácny typ nálezu s farebným označením v popise a jeden typ artefaktu.
- Jeden obchodník, jedna mena, základné zásobovanie a jedna príbehová úloha pre komunikačný uzol s individuálne uloženým progresom.
- PDA a funkčná herná vysielačka; jednoduchá fiktívna interakcia so stanicou, pri ktorej nepriateľská AI môže zariadenie odstaviť. Výpadok PDA nenaruší papierovú mapu a klasický kompas; výpadok vysielačky obmedzí rádiovú komunikáciu, nie lokálny hlasový chat. Základné odpočúvanie, rušenie a spotreba batérie patria do MVP; pokročilé odhaľovanie frekvencií a komplexné herné hackovanie sa rozšíria neskôr.
- Minimalistický HUD, papierová mapa, kompas, samostatné zdravotné okno, jednoduché svetlo a priestorový zvuk. Podzemný horor cez tmu, zvuk a stretnutia, nie nutne hotové vizuálne efekty.
- Jednoduchá skupina, lokálny textový chat, lokálny priestorový hlasový chat a rádiový hlasový chat cez funkčnú vysielačku naladenú na príslušnú hernú frekvenciu. Oživenie a reconnect v ďalších míľnikoch.
- Schválená základná podoba hlasovej komunikácie: samostatné PTT, lokálny hlas do 25 m s priestorovým zvukom a tlmením, dynamický rádiový dosah podľa zariadenia a prostredia, odpočúvanie frekvencií, rušenie, infekcia AI, rádiové zvukové efekty, batérie a spotreba energie, reakcie NPC na hlas, lokálna počuteľnosť reči pri rádiovom hovore, zákaz komunikácie so živými po definitívnej smrti alebo extrakcii. Základné ovládanie hlasitosti a stlmenia v UX; technické detaily v TDD. Balans dosahu rádia, spotreby a rušenia otvorený.

### 16.3 Vertikálny rez a ďalšie rozšírenia (navrhovaný postup)

- Vertikálny rez je reprezentatívna časť hry s výslednou atmosférou, animáciami, modelmi, zvukom a UX; nemusí obsahovať všetky systémy. Môže nadviazať na MVP.
- Priorita: doladiť časť mesta a metro, hororové stretnutie, rádiovú komunikáciu, riziko odhalenia AI a výpadok elektroniky; zmerať výkon na zvolenom staršom GPU.
- Neskôr pridať plný taktický pohyb, detailné časti tela, ďalšie survival efekty, údržbu a modifikácie zbraní, poistenie, komplexný barter, obchodovanie, crafting, moduly úkrytu, HUD okuliare, ďalšie NPC, mapy, kontrakty a komunitné projekty podľa schváleného dizajnu.
- Rozsah MVP je schválený. Poradie implementácie a detailný rozsah vertikálneho rezu sa spresnia v TDD a vývojovom pláne. Odloženie funkcie neznamená odstránenie zo schválenej dlhodobej vízie.

### 16.4 Navrhované kritériá dokončenia MVP

- Hráči dokážu pripraviť výbavu v lobby, pripojiť sa, stretnúť sa s PvP/PvE, nájsť predmety, prečkať emisiu a extrahovať alebo zomrieť.
- Server konzistentne vyhodnocuje výbavu, smrti, loot, emisie a extrakcie; úspešná extrakcia uloží predmety do skladu a smrť odstráni nechránené predmety bez duplikácií.
- Aspoň jedna úloha uloží individuálny progres po návrate do lobby a po ďalšom prihlásení.
- Výpadok elektroniky má použiteľnú analógovú alternatívu a podzemie poskytuje zreteľne odlišný zážitok.
- Hráči si dokážu posielať lokálne textové správy, rozprávať sa v dosahu lokálneho hlasového chatu a komunikovať cez funkčné vysielačky so zhodnou hernou frekvenciou. Pri vyradení vysielačky sa jej rádiový prenos zastaví, lokálny hlasový chat zostane funkčný. Overiť rozdielne frekvencie, odobratie rádia, výpadok zariadenia a zrozumiteľnosť hlasu.
- Pri testoch so 4–6 hráčmi sa overí kompletná herná slučka a komunikácia; následne sa vykoná záťažový test s 12 hráčmi. Greybox je pre MVP akceptovateľný; výtvarnú kvalitu a výkon hodnotiť priebežne.
- Playtesty preveria stabilitu, vytváranie napätia, zmysluplnosť rizika voči odmene a hustotu hráčov. Metriky výkonu a bezpečnosti budú definované v TDD.

## 17. Otvorené dizajnové rozhodnutia

Tieto otázky zatiaľ nie sú rozhodnuté. Budú dopĺňané postupne.

- Setting: časový odstup od katastrofy, motivácia AI, pôvod mutantov a anomálií, frakcie.
- Nová sieť: individuálny progres je schválený; konkrétne technologické etapy, funkcie, odomykacie misie a pravidlá odhalenia zostávajú otvorené.
- Podzemné objekty: pravidlá odomykania, vstupy, znovupoužiteľnosť a úloha v expedíciách.
- Vzácne nálezy: typy, farebné stupne v popise, ekonomika, dlhodobé využitie a distribúcia.
- Dynamické expedície: podmienky neskorého vstupu, veľkosť ďalších lokácií, pravidlá extrakcie a resetu; výsledok po 60-minútovom limite. Kapacita 12 hráčov, skupiny do 4 sú schválené.
- Radiačné emisie: frekvencia, trvanie, varovanie, ochrana a bezpečné presunutie anomálií a artefaktov.
- Obtiažnosť lokácií: konkrétne stupne, distribúcia vzácnej výbavy a pravidlá hororových stretnutí.
- Pohyb: konkrétne rýchlosti, stamina, váhové limity, hlučnosť, animácie a interakcie stavov.
- Combat: konkrétne parametre, typy zbraní a munície, modifikácie, podmienky porúch a opravy, pravidlá poškodenia ochrany.
- Zdravie: zóny tela, podmienky smrti, liečenie v expedícii a konkrétne efekty zranení; zdravotný stav sa medzi expedíciami automaticky obnoví.
- Survival: konkrétne prahy, tempo spotreby, účinky ochranného vybavenia, liečebné predmety a parametre psychologických efektov.
- PvE: konkrétne druhy mutantov, nepriateľské ľudské skupiny, bossovia, populácie, vzorce správania, odmeny a denno-nočný cyklus.
- PvP a multiplayer: pravidlá odpojenia a návratu, oživenie, identifikácia spoluhráčov, dočasná spolupráca a podmienky extrakcie.
- Komunikácia a elektronika: herné rádiové kanály, dosah, pravidlá herného hackovania, reakcie AI, infekcia a oprava zariadení, navigácia a sloty PDA/analógových pomôcok.
- Inventár: kapacity mriežky, limity hmotnosti, vnorené kontajnery, stackovanie, rýchle sloty, prehľadávanie, pravidlá chráneného a artefaktového kontajnera, poistenie.
- Progres: detailné úlohy, reputácia, technologické odomknutia, recepty, úkryt, komunitné projekty a dlhodobé ciele.
- Ekonomika: mena, ceny, výmenný obchod, priamy obchod, obchodníci a pravidlá poistenia.
- Lobby: navigácia 2D menu, prístup k výskumu artefaktov, pravidlá strelnice, úrovne a náklady vylepšovania modulov, príprava a výber expedície.
- Vizuál a zvuk: výtvarné referencie pre konkrétne mapy, grafické presety, minimálny hardvér a cieľové FPS, nastavenia prístupnosti.
- HUD: rozsah údajov v okuliaroch, podmienky získania, infekcie a obnovy, podoba samostatného zdravotného okna.
- Detailný rozsah vertikálneho rezu, rozdelenie neskorších verzií a presné parametre mechaník MVP; základný rozsah MVP je schválený.

## 18. Vývojové prostredie (kontext pre budúci TDD)

- Primárny pracovný počítač: Linux.
- Domáci desktop: Windows; dostupný na testovanie hráčskeho klienta.
- Vývojár má skúsenosti s programovaním.
- ChatGPT: dizajn, dokumentácia, plánovanie a revízia.
- Codex: implementácia, testy a úpravy repozitára.

Architektúra, konkrétna verzia Unity a multiplayerový framework budú definované a overené samostatne v technickej dokumentácii.

## 19. Ďalší krok

GDD v1.0 je schválený ako základná produktová vízia a rozsah MVP; verzia 1.2 ruší predchádzajúci doplnok komunitných serverov. Ďalším krokom je TDD (Technical Design Document). Navrhované poradie:

1. Zvoliť verziu Unity, renderovací pipeline a cieľové platformy klienta a servera; stanoviť merateľné výkonnostné ciele.
2. Vybrať a prakticky overiť multiplayerový framework a autoritatívny dedikovaný server, predikciu, synchronizáciu a hlasovú komunikáciu.
3. Navrhnúť vrstvy architektúry, model predmetov a transakcie inventára, perzistenciu, stav expedície, bezpečnosť a správu relácií.
4. Pripraviť Git repozitár, pravidlá pre Codex, testy, buildy a workflow medzi Linuxom a Windowsom.
5. Rozdeliť MVP na malé overiteľné úlohy s akceptačnými kritériami a implementovať technický prototyp.

Dokument zostáva živý. Otvorené dizajnové rozhodnutia sa dopĺňajú podľa potreby, testov a rozhodnutí používateľa. Názov hry, konkrétne technológie, časový plán a rozpočet nie sú zatiaľ určené.
