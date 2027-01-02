# Pytania i propozycje

Żadna pozycja z tego pliku nie jest decyzją. Po zgodzie użytkownika istotne trafiają do [rejestru decyzji](decyzje/README.md).

## Propozycje, na których opiera się plan

| Nr | Propozycja | Rozważana alternatywa |
|---|---|---|
| R6 | Prawdziwy dom: Home Assistant na osobnym, stale włączonym urządzeniu. Symulowany dom ([0036](decyzje/0036-symulowany-dom.md)): kontener na tym samym komputerze | na tym samym komputerze: taniej, ale dom przestaje działać po jego wyłączeniu |

## Do ustalenia później

| Nr | Pytanie | Przed etapem |
|---|---|---|
| U6 | Czy i jak udostępnić interfejs innym urządzeniom w sieci domowej? Wymaga otwarcia portu, szyfrowania i logowania urządzeń | 6 |
| P8 | Jakie prawdziwe urządzenia podłączyć? Symulowany dom na to nie czeka | druga część 5 |
| G1 | Słuchawki czy głośniki? Od tego zależy, czy potrzebne jest usuwanie echa | 4 |

## Proponowane rozszerzenia koncepcji

| Pomysł | Korzyść | Koszt | Etap |
|---|---|---|---|
| Model oszczędny zamiast pełnego, gdy karta ma być wolna dla gry, a polecenie wymaga modelu. Dziś zgoda kończy rezerwację i wczytuje pełny | V odpowie podczas gry, a gra straci mniej pamięci | mały. Ryzyko: gra, której brakuje pamięci, i tak może zwolnić, więc pytanie musi podać, ile karty zajmie model. Zależy od pomiaru w 3.12 | 3, po pomiarze |
| Kilka komputerów, jeden V | „otwórz Spotify na laptopie”; wspólna pamięć i zgody | średni: port w sieci domowej i szyfrowanie | 6 |

### Lista pomysłów z 2027-01-02

Zebrane na prośbę użytkownika przy planowaniu etapu 4. Kolejność oznacza rekomendację. Cztery przyjęte pomysły są już w [planie](plan.md): kopia zapasowa (3.13), dyktowanie (4.8), wyciszanie Discorda (4.9) i zaznaczony tekst (początek etapu 6).

| Pomysł | Korzyść | Koszt | Rekomendacja |
|---|---|---|---|
| „Dzień dobry”: pogoda, przypomnienia i stan komputera w trzech zdaniach | pożytek z głosu od rana, zwykła rutyna | mały | tak, po zadaniu 4.4 |
| Projekty: „otwórz projekt X”, niezapisane zmiany w gicie, stan kontenerów | mniej klikania na początku pracy | średni, nowy moduł tylko do odczytu i otwierania | tak, etap 6 |
| Kalendarz: najbliższe wydarzenia i przypomnienia o nich | „co mam dziś?” obejmuje cały dzień | średni, wymaga połączenia z kontem albo pliku ICS | tak, etap 6, po wyborze kalendarza |
| Notatki: „zanotuj…”, „pokaż notatki o…” w zwykłych plikach Markdown | szybkie myśli bez otwierania programu | mały, nowy moduł | tak, etap 6 |
| Własny skrót klawiszowy dla rutyny | tryb gry jednym klawiszem | mały | może, gdy głos nie wystarczy |
| Rozpoznawanie, kto mówi | inne zgody dla domowników | duży, a wynik jest niepewny | nie teraz, V ma jednego użytkownika |
| Stałe nagrywanie i streszczanie rozmów | V „pamięta wszystko” | duży | nie, kłóci się z zasadą, że nagrań nie zapisujemy |
