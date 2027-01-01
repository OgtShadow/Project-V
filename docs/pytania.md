# Pytania i propozycje

Żadna pozycja z tego pliku nie jest decyzją. Po zgodzie użytkownika istotne trafiają do [rejestru decyzji](decyzje/README.md).

## Propozycje, na których opiera się plan

| Nr | Propozycja | Rozważana alternatywa |
|---|---|---|
| R12 | Zadania interfejsu w etapie 2 według rozdziału 7 [interfejsu](interfejs.md) | inny podział lub kolejność |
| R5 | Szybki pasek i okno w etapie 2, głos w etapie 4 | najpierw głos: efektowniej, ale błędy mowy i modelu trudno wtedy rozróżnić |
| R6 | Home Assistant na osobnym, stale włączonym urządzeniu | na tym samym komputerze: taniej, ale dom przestaje działać po jego wyłączeniu |
| R8 | Zatwierdzony tryb zapisuje się jako rutyna i działa później bez modelu | model układa kroki za każdym razem: elastyczniej, ale wolniej i mniej przewidywalnie |

## Do ustalenia później

| Nr | Pytanie | Przed etapem |
|---|---|---|
| P4 | Przenieść klon repozytorium poza OneDrive? Rekomendacja: tak, bo synchronizacja może blokować pliki Gita i kompilacji | 1, zadanie 1.1 |
| M1 | Czy pominąć Bielika w porównaniu modeli? Jego [regulamin](https://www.bielik.ai/regulamin) zabrania przetwarzania danych osobowych. Rekomendacja: tak, porównać Qwen i Gemmę | 1, zadanie 1.7 |
| P5 | Jakie foldery V może porządkować? | 2 |
| P6 | Czy poza Spotify jest inny program do muzyki? | 2 |
| P10 | Co dokładnie otwierają i zamykają tryb pracy i tryb gry? | 3 |
| U6 | Czy i jak udostępnić interfejs innym urządzeniom w sieci domowej? Wymaga otwarcia portu, szyfrowania i logowania urządzeń | 6 |
| P13 | Jak długo trzymać historię ciągłej rozmowy? Rekomendacja: dopóki użytkownik jej nie usunie, bo inaczej wyszukiwanie traci sens | 2 |
| P7 | Jakie słowo ma wybudzać asystenta? Samo „V” jest za krótkie, lepsze byłyby 2 do 4 sylab | 4 |
| P8 | Jakie urządzenia są w domu i czy działa już Home Assistant? | 5 |

## Proponowane rozszerzenia koncepcji

| Pomysł | Korzyść | Koszt | Etap |
|---|---|---|---|
| Jedna zgoda na cały tryb | „zaczynamy pracę” pokazuje listę kroków raz, zamiast pytać o każdy | mały | 3 |
| Cofanie całej grupy | „cofnij tryb pracy” przywraca to, co da się przywrócić | mały, gdy dziennik od początku zapisuje grupę | 1, dane; 3, polecenie |
| „Zwolnij kartę” na czas gry | asystent nie zabiera pamięci GPU | mały | 3, razem z trybem gry |
| Kilka komputerów, jeden V | „otwórz Spotify na laptopie”; wspólna pamięć i zgody | średni: port w sieci domowej i szyfrowanie | 6 |
| Moduł pogody | pierwszy moduł działający w kontenerze i korzystający z internetu | mały | 2 |
