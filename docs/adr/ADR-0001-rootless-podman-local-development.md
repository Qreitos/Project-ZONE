# ADR-0001 — Rootless Podman pri lokálnom vývoji

Schválené 18. decembra 2026 pre BOOT-005. Súvisí s BOOT-006 a API-001.

## Kontext a alternatívy

Fedora poskytuje Podman v používateľskom režime, Compose a používateľský
socket s rozhraním kompatibilným s Docker API. Docker Engine by vyžadoval
prístup k systémovému daemonu. Rootless Docker by vyžadoval ďalšiu lokálnu
konfiguráciu. Experiment s PostgreSQL 18.7 a Testcontainers 2 overil
používateľský Podman aj pri zapnutom SELinux.

## Rozhodnutie

Lokálne používame Rootless Podman a podman-compose. Spoločný Compose súbor
a OCI obrazy zachovávajú kompatibilitu s Dockerom. Praktický test Docker
runtime v GitHub Actions patrí do BOOT-006. Produkčná orchestrácia sa nemení.

Vývojová databáza používa loopback a vlastný trvalý zväzok. Testcontainers
spúšťa dočasnú databázu s jedinečnými údajmi a dynamickým portom na loopbacku.
Datasource Dev Services sú vypnuté. Lokálny skript overuje identitu socketu
a vypína Ryuk iba pre daný proces. Docker a CI používajú predvolené správanie.
Socket nevystavujeme cez TCP ani ho neposkytujeme aplikačným kontajnerom.

## Dôsledky

Vývojár nepotrebuje systémový Docker daemon. Rozdiely medzi Compose providermi
vyžadujú test oboch prostredí. Bez Ryuku musíme zastavovať vlastné kontajnery
pri ukončení testov a kontrolovať zvyšné zdroje podľa jedinečného označenia
behu. Po páde hostiteľa treba vlastníctvo overiť ručne. Plošný cleanup,
privilegované kontajnery a vypnutie SELinux nie sú súčasťou postupu.

## Súvisiace rozhodnutie o testoch

Quarkus Platform BOM 3.40.2.1 spravuje JUnit Jupiter aj jeho engine vo verzii
6.1.3. Prechod z JUnit 5 zachováva model Jupiter a vyhýba sa ručnému
prepisovaniu verzií testovacej platformy a konfliktom s quarkus-junit.
