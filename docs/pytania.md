# Pytania i propozycje

Żadna pozycja z tego pliku nie jest decyzją. Po zgodzie użytkownika istotne trafiają do [rejestru decyzji](decyzje/README.md).

## Propozycje, na których opiera się plan

| Nr | Propozycja | Rozważana alternatywa |
|---|---|---|
| R5 | Szybki pasek i okno w etapie 2, głos w etapie 4 | najpierw głos: efektowniej, ale błędy mowy i modelu trudno wtedy rozróżnić |
| R6 | Home Assistant na osobnym, stale włączonym urządzeniu | na tym samym komputerze: taniej, ale dom przestaje działać po jego wyłączeniu |
| R8 | Zatwierdzony tryb zapisuje się jako rutyna i działa później bez modelu | model układa kroki za każdym razem: elastyczniej, ale wolniej i mniej przewidywalnie |

## Do ustalenia później

| Nr | Pytanie | Przed etapem |
|---|---|---|
| M2 | Czy `files` ma pomijać repozytoria z kodem w OneDrive? Rekomendacja: tak, każdy folder z `.git` razem z zawartością | 2 |
| M3 | Szczegóły limitu miejsca: wartość początkowa, kolejność usuwania i wyjątki według [architektury](architektura.md#przechowywanie) | 2 |
| R13 | Zadania modułów etapu 2 (2.10–2.13) według [planu](plan.md) | 2 |
| P7 | Jak wymawiasz „V”: „wi” czy „fał”? Od tego zależy trenowanie zwrotu | 4 |
| U6 | Czy i jak udostępnić interfejs innym urządzeniom w sieci domowej? Wymaga otwarcia portu, szyfrowania i logowania urządzeń | 6 |
| P8 | Jakie urządzenia są w domu i czy działa już Home Assistant? | 5 |

## Proponowane rozszerzenia koncepcji

| Pomysł | Korzyść | Koszt | Etap |
|---|---|---|---|
| Jedna zgoda na cały tryb | „zaczynamy pracę” pokazuje listę kroków raz, zamiast pytać o każdy | mały | 3 |
| Cofanie całej grupy | „cofnij tryb pracy” przywraca to, co da się przywrócić | mały, gdy dziennik od początku zapisuje grupę | 1, dane; 3, polecenie |
| „Zwolnij kartę” na czas gry | asystent nie zabiera pamięci GPU | mały | 3, razem z trybem gry |
| Kilka komputerów, jeden V | „otwórz Spotify na laptopie”; wspólna pamięć i zgody | średni: port w sieci domowej i szyfrowanie | 6 |
