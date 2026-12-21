# BOOT-006 — Testy Unity a backendu, Docker a GitHub Actions

[Zadanie #12](https://github.com/Qreitos/Project-ZONE/issues/12) nadväzuje na
[BOOT-005, AC-50](BOOT-005.md) a [ADR-0001](../adr/ADR-0001-rootless-podman-local-development.md).
Lokálne používame rootless Podman. Kompatibilitu s Dockerom dokladá úspešný
beh [Backend CI](https://github.com/Qreitos/Project-ZONE/actions/workflows/backend-ci.yml)
pre kontrolovanú revíziu.

[Prvý beh PR #13](https://github.com/Qreitos/Project-ZONE/actions/runs/50826755542)
overil Docker Compose, SQL z kontajnera a Testcontainers. Po nezávislej
kontrole sme presunuli SQL skúšku na publikovaný TCP port, aby dočasná
inštancia počas inicializácie nemohla predčasne potvrdiť pripravenosť.
Pri kontrole výsledku použi beh pre aktuálny commit [PR #13](https://github.com/Qreitos/Project-ZONE/pull/13/checks).

## Opakovanie lokálnych kontrol

1. Na Fedore spusti oba režimy Unity podľa [README](../../README.md).
   Skontroluj návratový kód, nové XML a počty vykonaných testov. EditMode
   overuje štart, profily a závislosti. PlayMode prechádza cez Lobby do mapy
   a overuje aj opakovaný štart a súbežné načítavanie.
2. Priprav JDK 25 a podman.socket podľa [návodu backendu](../../backend/README.md).
   V koreňovom adresári spusti postupne nasledujúce príkazy. Kontrola reportov
   vyžaduje Python 3.11 alebo novší. Posledný test
   balenia potrebuje Maven cache z úspešného zostavenia.

```bash
python3 -B backend/scripts/test_ci_reports.py -v
backend/scripts/verify-podman.sh
python3 -B backend/scripts/test_verify_podman.py -v
python3 -B backend/scripts/test_packaging.py -v
git diff --check
```

Pri kontrole 21. decembra 2026 prešlo v Unity 6000.7.1f1 na Fedore
9 testov EditMode a 3 PlayMode. Maven cez rootless Podman vykonal
6 testov Surefire a 13 Failsafe bez chýb a preskočení. Prešlo aj 8 testov
lokálneho spúšťača, 3 testy balenia a 8 testov kontroly reportov.
Windows a GameCI vrátane overenia
licencie ostávajú samostatnými kontrolami.

## Ako čítať výsledky CI

[Workflow](../../.github/workflows/backend-ci.yml) sa spúšťa pri PR a pri
odoslaní do `main` pre zmeny v `backend/`, `contracts/`,
`infrastructure/compose/` alebo v samotnom workflow. Na hostovanom Linuxe
má iba oprávnenie na čítanie obsahu repozitára. Nepotrebuje projektové
tajomstvá ani prístup k vývojovej databáze.

| Kontrola | Dôkaz úspechu |
| --- | --- |
| Docker Compose | Platná konfigurácia, zdravá služba a SQL odpoveď `180007` cez `127.0.0.1:15432` pre PostgreSQL 18.7. Po skončení kroku sa odstráni iba projekt daného behu vrátane jeho zväzku. |
| Kontrola reportov | Syntetické testy overujú aj chýbajúci report, prázdnu sadu, chyby, preskočenie, chýbajúci balík a zachovanie chyby Mavenu. |
| Maven Wrapper | JDK 25 a `./mvnw -B -ntp clean verify` vrátane JUnit Jupiter 6, REST Assured, Flyway a PostgreSQL Testcontainers. Každá testovacia databáza používa vlastné pripojenie. Ryuk používa predvolené nastavenia. |
| Výsledok | Samostatné počty Surefire a Failsafe, všetky povinné metódy vrátane 11 prípadov neplatnej konfigurácie a prítomný Quarkus fast-jar. |

Pri zmene názvov povinných prípadov alebo číslovania parametrov v XML
skontroluj [zoznam v skripte](../../backend/scripts/ci_reports.py) aj jeho
[nezávislé testovacie vzorky](../../backend/scripts/test_ci_reports.py).
Nové prípady sa počítajú automaticky. Ak majú byť povinné aj pri zmene
výberu testov, doplň ich do zoznamu a vzoriek.

CI overí odtlačky dočasných testovacích hesiel vo výstupe a v `target/`
vrátane vnorených archívov. Surové logy, XML ani balík sa nezverejňujú.
Pri zlyhaní reprodukuj príslušný krok v čistom checkoute, na Dockeri
podľa návodu backendu. Do PR uveď odkaz na konkrétny beh, výsledky
a obmedzenia bez hesiel a obsahu lokálnej konfigurácie.
