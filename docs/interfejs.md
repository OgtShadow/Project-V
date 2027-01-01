# Interfejs

**Stan:** propozycja, etap 2. Nic z tego pliku nie jest jeszcze zbudowane. Ustalenia, z których projekt wynika, są oznaczone słowem **Ustalone**, reszta to **Propozycja**.

Makieta do klikania: [Project V: okno asystenta](https://claude.ai/artifact/4EKS5Wz5q4x3uHrcghCRe8) (prywatna, widzi ją tylko autor projektu).

## 1. Z czego wynika projekt

| Ustalone | Skutek w interfejsie |
|---|---|
| Przed działaniem nieodwracalnym V pyta, a zgodę można nadać na stałe ([0012](decyzje/0012-stale-zgody.md)) | pytanie pokazuje dokładnie, co się stanie, i ma trzy odpowiedzi |
| Wszystko jest w dzienniku, a działania odwracalne mają osobny ([0007](decyzje/0007-dwa-dzienniki.md)) | „Cofnij” jest przy wyniku i w dzienniku |
| Podstawy działają bez modelu ([0010](decyzje/0010-podstawy-bez-modelu.md)) | okno działa dalej i mówi, czego teraz nie zrobi |
| Moduły są niezależne ([0005](decyzje/0005-system-modulow.md)) | moduł nie ma własnych okien, więc nowy nie wymaga zmian w interfejsie |
| Zgodę nadaje tylko użytkownik | przyciski zgody są w oknie V, a model ich nie naciśnie |

## 2. Dwa okna, dwa zadania

**Propozycja.** Pasek służy do mówienia V, co ma zrobić. Centrum służy do sprawdzania i ustawiania.

| Miejsce | Do czego | Jak się otwiera |
|---|---|---|
| **Ikona w zasobniku** | stan V | zawsze widoczna; kliknięcie otwiera pasek |
| **Pasek** | polecenie, pytanie o zgodę, wynik, „Cofnij” | skrót klawiszowy, ikona |
| **Centrum** | dziennik, przypomnienia, rutyny, zgody, moduły, ustawienia | przycisk w pasku |
| **Powiadomienie** | przypomnienie, podpowiedź, awaria, pytanie przy schowanym pasku | samo |

Pasek pojawia się nad bieżącym programem, a `Esc` lub ponowny skrót go chowa. Schowanie nie przerywa pracy ani nie odpowiada na pytanie.

Podgląd: [interfejs.svg](diagramy/interfejs.svg)

```plantuml
@startuml interfejs
!pragma layout smetana
skinparam shadowing false
hide empty description
title Stany okna V
state "Schowany" as H
state "Pasek: wpisywanie" as I
state "Pasek: praca" as W
state "Pasek: pytanie o zgodę" as Q
state "Pasek: wynik" as R
state "Centrum" as C
state "Powiadomienie" as N
[*] --> H
H --> I : skrót lub ikona
I --> W : polecenie
W --> R : gotowe lub błąd
W --> Q : działanie wymaga zgody
Q --> W : tak, tym razem\nlub zawsze
Q --> R : nie albo 5 minut\nbez odpowiedzi
R --> I : następne polecenie
R --> W : „Cofnij”
I --> C : „Otwórz centrum”
I --> H : Esc
R --> H : Esc
C --> H : zamknięcie
H --> N : pytanie, przypomnienie,\npodpowiedź lub awaria
N --> Q : „Pokaż pytanie”
N --> H : odpowiedź lub zamknięcie
@enduml
```

## 3. Zachowanie

**Pytanie o zgodę.** Pokazuje podgląd, np. „31 dokumentów do folderu Dokumenty”, a przyciski nazywają czynność: „Przenieś”, „Zawsze w tym folderze”, „Nie”. Ostrzeżenie w kolorze dostaje tylko to, czego nie da się cofnąć. `Enter` nigdy nie zatwierdza takiego działania, więc przypadkowe naciśnięcie nic nie zepsuje. Po 5 minutach pytanie wygasa jako odmowa.

**Tryb z kilku kroków.** „Czas na granie” pokazuje jedną listę. Każdy krok można pominąć, a zatwierdzoną listę zapisać jako rutynę. Przycisk „Cofnij” pod wynikiem cofa całą grupę oprócz kroków nieodwracalnych i mówi, czego nie przywrócił.

**Stała zgoda.** V działa od razu, ale zawsze pokazuje wynik. Zgodę odwołuje się w centrum.

**Brak modelu.** Ikona i stopka paska to pokazują. Polecenie, które wymaga modelu, dostaje odpowiedź z przyciskiem „Załaduj model”.

**Brak rdzenia.** V mówi, że nie ma połączenia, i próbuje je odzyskać. Przycisk „Uruchom rdzeń” wymaga, aby węzeł umiał uruchomić kontener. To nowe zadanie do zaplanowania.

**Podpowiedzi.** Najwyżej jedna naraz, nigdy w trakcie gry ani pełnego ekranu. „Nie teraz” ucisza ten sam temat na tydzień.

**Język.** Krótkie zdania, po fakcie zawsze to, co faktycznie zrobiono. Żart jest dozwolony po udanym zadaniu, nigdy w pytaniu o zgodę ani przy błędzie.

## 4. Moduły a interfejs

**Propozycja.** Moduł nie dostarcza kodu okna. Zwraca wynik w jednym z czterech kształtów, a okno umie je narysować: **tekst**, **lista**, **plan do zatwierdzenia**, **lista kroków**. Nieznany kształt pokazuje się jako tekst. Nazwa, opis i sieć w dziale „Moduły” pochodzą z `module.json`.

Dzięki temu głos w etapie 4 użyje tych samych wyników, tylko je odczyta.

## 5. Wygląd

- **Znak:** litera V z dwóch ramion. Stan ikony widać po kształcie, a nie tylko po kolorze: pełne ramiona to gotowość, pierścień to praca, kropka to pytanie, jedno puste ramię to brak modelu, dwa puste to brak rdzenia.
- **Kolory:** biel i grafit, kobalt dla głównej czynności, ceglasty tylko dla nieodwracalnych. Wygląd jasny i ciemny, domyślnie taki jak w Windowsie.
- **Technika:** WPF ma [motyw Fluent z trybem jasnym i ciemnym](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90), więc obie wersje nie wymagają osobnych okien.
- **Dostępność:** wszystko da się obsłużyć klawiaturą, a przyciski mają podpisy.

## 6. Czego wymaga od rdzenia

Okno potrzebuje wiadomości wysyłanych przez rdzeń w chwili zdarzenia: postępu, pytania o zgodę, przypomnienia i zmiany stanu. Lista endpointów z [architektury](architektura.md) tego nie obejmuje. **Propozycja:** przesyłać je stałym połączeniem, które węzeł i tak utrzymuje z rdzeniem, więc bez nowego portu.

Centrum potrzebuje też odczytu i usuwania przypomnień oraz rutyn, a także włączania modułów.

## 7. Podział na zadania etapu 2

**Propozycja**, do przeniesienia do [planu](plan.md) po zgodzie.

| Zadanie | Gotowe, gdy |
|---|---|
| Ikona i pasek | skrót otwiera pasek z dowolnego programu, a polecenie z etapu 1 działa jak w konsoli |
| Pytanie o zgodę i cofanie | trzy odpowiedzi działają, schowanie paska nie gubi pytania, a „Cofnij” odwraca działanie |
| Centrum: dziennik, zgody, moduły, ustawienia | każdą zgodę da się odwołać, a nowy moduł pojawia się bez zmian w kodzie okna |
| Powiadomienia i awarie | brak modelu i rdzenia mają własny komunikat, a okno samo wraca po odzyskaniu połączenia |

Przypomnienia dochodzą razem ze swoim modułem, a rutyny w etapie 3.

## 8. Otwarte pytania

| Nr | Pytanie | Rekomendacja |
|---|---|---|
| U1 | Pasek na środku, panel z boku czy zwykłe okno rozmowy? | pasek: najszybszy i nie zajmuje miejsca |
| U2 | Jaki skrót klawiszowy? | `Alt + Spacja`, z możliwością zmiany. Może go już używać inny program, np. [PowerToys Run](https://learn.microsoft.com/en-us/windows/powertoys/run), i wtedy V poprosi o wybór innego. W Windowsie ten skrót otwiera też menu okna (przenieś, minimalizuj), więc V zastąpi je we wszystkich programach |
| U3 | Czy kierunek wyglądu z makiety pasuje? | tak jak w makiecie |
