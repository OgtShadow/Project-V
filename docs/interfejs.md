# Interfejs

**Stan:** projekt na etap 2, nic z tego pliku nie jest jeszcze zbudowane. **Ustalone** (2027-01-01): główne okno to typowe okno czatu, w układzie podobnym do aplikacji Claude i Ollama, a tło jest ciemne z bardzo lekkim fioletowym gradientem i astralnym akcentem ([0020](decyzje/0020-ciemny-wyglad.md)). Decyzja [0021](decyzje/0021-okno-czatu.md) zastąpiła wcześniejszy wybór panelu z boku ekranu. Pozostałe szczegóły to **Propozycja**, chyba że oznaczono inaczej.

Do projektu powstała klikalna makieta. Jest prywatna i leży poza repozytorium.

## 1. Z czego wynika projekt

| Ustalone | Skutek w interfejsie |
|---|---|
| Przed działaniem nieodwracalnym V pyta, a zgodę można nadać na stałe ([0012](decyzje/0012-stale-zgody.md)) | pytanie pokazuje dokładnie, co się stanie, i ma trzy odpowiedzi |
| Wszystko jest w dzienniku, a działania odwracalne mają osobny ([0007](decyzje/0007-dwa-dzienniki.md)) | „Cofnij” jest przy wyniku i w dzienniku |
| Podstawy działają bez modelu ([0010](decyzje/0010-podstawy-bez-modelu.md)) | okno działa dalej i mówi, czego teraz nie zrobi |
| Moduły są niezależne ([0005](decyzje/0005-system-modulow.md)) | moduł nie ma własnych okien, więc nowy nie wymaga zmian w interfejsie |
| Zgodę nadaje tylko użytkownik | przyciski zgody są w oknie V, a model ich nie naciśnie |

## 2. Okno czatu

**Ustalone.** V ma zwykłe okno aplikacji, w którym najważniejsza jest rozmowa. Od tego układu zaczynamy dalsze zmiany.

**Propozycja** szczegółów:

| Część | Co zawiera |
|---|---|
| **Pasek boczny**, zwijany | „Nowa rozmowa”, lista rozmów według dni, niżej działy: Dziennik, Przypomnienia, Rutyny, Zgody, Moduły, Ustawienia |
| **Rozmowa** | wiadomości użytkownika po prawej, odpowiedzi V po lewej, pod nimi plany, listy kroków i przycisk „Cofnij” |
| **Pole wiadomości** | na dole okna, a w nowej rozmowie na środku razem z przykładami poleceń. Obok nazwa modelu i „Zwolnij kartę” |
| **Dział** | otwiera się w miejscu rozmowy |
| **Ikona w zasobniku** | stan V; kliknięcie otwiera okno |
| **Powiadomienie** | przypomnienie, podpowiedź, awaria, pytanie przy schowanym oknie |

- Zamknięcie okna chowa je do zasobnika. Przypomnienia i rutyny działają dalej, a czekające pytanie nie znika.
- Pytanie czekające w innej rozmowie oznacza kropka na liście.
- Rozmowa dostaje tytuł z pierwszego polecenia. Jak długo V przechowuje rozmowy, to otwarte pytanie P13 w [pytaniach](pytania.md).
- Dziennik, zgody i „cofnij” są wspólne dla wszystkich rozmów.

Podgląd: [interfejs.svg](diagramy/interfejs.svg)

```plantuml
@startuml interfejs
!pragma layout smetana
skinparam shadowing false
hide empty description
title Stany okna V
state "Schowane w zasobniku" as H
state "Nowa rozmowa" as I
state "Praca" as W
state "Pytanie o zgodę" as Q
state "Wynik w rozmowie" as R
state "Dział, np. Dziennik" as C
[*] --> I
H --> I : ikona lub skrót
I --> H : zamknięcie okna
I --> W : polecenie
W --> R : gotowe lub błąd
W --> Q : działanie wymaga zgody
Q --> W : tak, tym razem\nlub zawsze
Q --> R : nie albo 5 minut\nbez odpowiedzi
R --> W : następne polecenie\nlub „Cofnij”
R --> I : „Nowa rozmowa”
I --> C : wybór działu
C --> I : „Nowa rozmowa”
@enduml
```

Okno można schować, a dział lub inną rozmowę otworzyć w każdym stanie. Diagram pokazuje to raz, żeby był czytelny.

## 3. Zachowanie

**Pytanie o zgodę.** Pokazuje podgląd, np. „31 dokumentów do folderu Dokumenty”, a przyciski nazywają czynność: „Przenieś”, „Zawsze w tym folderze”, „Nie”. Ostrzeżenie w kolorze dostaje tylko to, czego nie da się cofnąć. `Enter` nigdy nie zatwierdza takiego działania, więc przypadkowe naciśnięcie nic nie zepsuje. Po 5 minutach pytanie wygasa jako odmowa.

**Tryb z kilku kroków.** „Czas na granie” pokazuje jedną listę. Każdy krok można pominąć, a zatwierdzoną listę zapisać jako rutynę. Przycisk „Cofnij” pod wynikiem cofa całą grupę oprócz kroków nieodwracalnych i mówi, czego nie przywrócił.

**Stała zgoda.** V działa od razu, ale zawsze pokazuje wynik. Zgodę odwołuje się w dziale „Zgody”.

**Brak modelu.** Ikona i pole wiadomości to pokazują. Polecenie, które wymaga modelu, dostaje odpowiedź z przyciskiem „Załaduj model”.

**Brak rdzenia.** V mówi, że nie ma połączenia, i próbuje je odzyskać. Przycisk „Uruchom rdzeń” wymaga, aby węzeł umiał uruchomić kontener. To nowe zadanie do zaplanowania.

**Podpowiedzi.** Najwyżej jedna naraz, nigdy w trakcie gry ani pełnego ekranu. „Nie teraz” ucisza ten sam temat na tydzień.

**Język.** Krótkie zdania, po fakcie zawsze to, co faktycznie zrobiono. Żart jest dozwolony po udanym zadaniu, nigdy w pytaniu o zgodę ani przy błędzie.

## 4. Moduły a interfejs

**Propozycja.** Moduł nie dostarcza kodu okna. Zwraca wynik w jednym z czterech kształtów, a okno umie je narysować: **tekst**, **lista**, **plan do zatwierdzenia**, **lista kroków**. Nieznany kształt pokazuje się jako tekst. Nazwa, opis i sieć w dziale „Moduły” pochodzą z `module.json`.

Dzięki temu głos w etapie 4 użyje tych samych wyników, tylko je odczyta.

## 5. Wygląd

- **Znak:** litera V z dwóch ramion. Stan ikony widać po kształcie, a nie tylko po kolorze: pełne ramiona to gotowość, pierścień to praca, kropka to pytanie, jedno puste ramię to brak modelu, dwa puste to brak rdzenia.
- **Tło:** ustalone. Ciemne, z bardzo lekkim przejściem w fiolet i kilkoma ledwo widocznymi, nieruchomymi gwiazdami. Gradient biegnie od `#12101F` przez `#191430` do `#2A1D49`.
- **Kolory:** jasny fiolet `#B3A9FF` dla głównej czynności i przycisku wysyłania, koralowy tylko dla tego, czego nie da się cofnąć, i dla czekającego pytania. Jasny wygląd zostaje jako opcja w ustawieniach.
- **Technika:** własne kolory w WPF. Wbudowany [motyw Fluent](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90) może być podstawą kontrolek.
- **Dostępność:** wszystko da się obsłużyć klawiaturą, a przyciski mają podpisy.

## 6. Czego wymaga od rdzenia

Okno potrzebuje wiadomości wysyłanych przez rdzeń w chwili zdarzenia: postępu, pytania o zgodę, przypomnienia i zmiany stanu. Lista endpointów z [architektury](architektura.md) tego nie obejmuje. **Propozycja:** przesyłać je stałym połączeniem, które węzeł i tak utrzymuje z rdzeniem, więc bez nowego portu.

Baza ma już pole rozmowy w tabeli `message`, ale okno potrzebuje też listy rozmów, otwierania starszej i zakładania nowej. Potrzebuje również odczytu i usuwania przypomnień oraz rutyn, a także włączania modułów.

## 7. Podział na zadania etapu 2

**Propozycja**, do przeniesienia do [planu](plan.md) po zgodzie.

| Zadanie | Gotowe, gdy |
|---|---|
| Okno czatu i zasobnik | rozmowy można zakładać, otwierać i usuwać, zamknięcie okna niczego nie przerywa, a polecenie z etapu 1 działa jak w konsoli |
| Pytanie o zgodę i cofanie | trzy odpowiedzi działają, schowanie okna nie gubi pytania, a „Cofnij” odwraca działanie |
| Działy: dziennik, zgody, moduły, ustawienia | każdą zgodę da się odwołać, a nowy moduł pojawia się bez zmian w kodzie okna |
| Powiadomienia i awarie | brak modelu i rdzenia mają własny komunikat, a okno samo wraca po odzyskaniu połączenia |

Przypomnienia dochodzą razem ze swoim modułem, a rutyny w etapie 3.

## 8. Otwarte pytania

| Nr | Pytanie | Rekomendacja |
|---|---|---|
| U2 | Jaki skrót klawiszowy? | `Alt + Spacja`, z możliwością zmiany. Może go już używać inny program, np. [PowerToys Run](https://learn.microsoft.com/en-us/windows/powertoys/run), i wtedy V poprosi o wybór innego. W Windowsie ten skrót otwiera też menu okna (przenieś, minimalizuj), więc V zastąpi je we wszystkich programach |
| U5 | Czy podobieństwo do aplikacji Claude i Ollama dotyczy tylko układu, czy też technologii? | układ. Jeśli okno ma powstać w technologii webowej, zmieni to propozycję WPF w [architekturze](architektura.md) |
