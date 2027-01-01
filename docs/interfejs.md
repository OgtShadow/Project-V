# Interfejs

**Stan:** projekt na etap 2, nic z tego pliku nie jest jeszcze zbudowane. Budowa zaczyna się po całym etapie 1.

**Ustalone** (2027-01-01, po dyskusji):

- główny sposób pracy to **szybki pasek** otwierany skrótem klawiszowym. Służy tylko do pisania, znika po kliknięciu, a kliknięcie logo otwiera okno;
- pełne okno jest **kafelkowe**: po lewej działy i ekran „Dzisiaj”, po prawej, na większej części, **jeden ciągły czat**;
- kafelki można **poszerzać i zwężać**;
- „Zgody” i „Moduły” są częścią **Ustawień**;
- czat obsługuje **komendy** i **sam zarządza kontekstem**;
- gdy V wykonuje kroki, czat dzieli się w poziomie i pojawia się **kafelek z krokami**;
- tło jest ciemne, lekko fioletowe ([0020](decyzje/0020-ciemny-wyglad.md)), i **reaguje na to, co robi V**;
- interfejs powstaje w **technologii webowej** wewnątrz programu dla Windows.

Układ opisuje decyzja [0023](decyzje/0023-szybki-pasek-i-kafelki.md), która zastąpiła wcześniejsze okno z listą rozmów, a technologię decyzja [0024](decyzje/0024-interfejs-webowy.md). Pozostałe szczegóły to **Propozycja**, chyba że oznaczono inaczej.

Do projektu powstała klikalna makieta. Jest prywatna i leży poza repozytorium.

## 1. Z czego wynika projekt

| Ustalone | Skutek w interfejsie |
|---|---|
| Przed działaniem nieodwracalnym V pyta, a zgodę można nadać na stałe ([0012](decyzje/0012-stale-zgody.md)) | pytanie pokazuje dokładnie, co się stanie, i ma trzy odpowiedzi |
| Wszystko jest w dzienniku, a działania odwracalne mają osobny ([0007](decyzje/0007-dwa-dzienniki.md)) | „Cofnij” jest przy wyniku i w dzienniku |
| Podstawy działają bez modelu ([0010](decyzje/0010-podstawy-bez-modelu.md)) | okno działa dalej i mówi, czego teraz nie zrobi |
| Moduły są niezależne ([0005](decyzje/0005-system-modulow.md)) | moduł nie ma własnych okien, więc nowy nie wymaga zmian w interfejsie |
| Zgodę nadaje tylko użytkownik | przyciski zgody są w oknie V, a model ich nie naciśnie |

## 2. Pasek i okno

### Szybki pasek

Skrót `Win + Alt + V` (ustalony) otwiera pasek nad bieżącym programem. `Win + V` odpadł, bo [otwiera w Windowsie historię schowka](https://support.microsoft.com/en-us/help/4101165/accessories-keyboard-shortcuts). Skrót da się zmienić w ustawieniach, bo Microsoft [zastrzega skróty z klawiszem Windows dla systemu](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) i przyszła wersja może go zająć.

- **Tylko pisanie.** Pasek to logo i pole tekstowe. Nie ma w nim odpowiedzi, pytań ani listy kroków.
- **Kliknięcie chowa pasek**, tak samo jak `Esc` i ponowny skrót. **Propozycja:** gdy w polu jest już tekst, kliknięcie w niego tylko przesuwa kursor, żeby dało się poprawić literówkę.
- **Kliknięcie logo otwiera okno** z tą samą rozmową.
- **Propozycja:** `Enter` wysyła polecenie i też chowa pasek. Odpowiedź, postęp i pytanie o zgodę pokazuje wtedy powiadomienie w rogu ekranu.

| Powiadomienie | Przyciski |
|---|---|
| Odpowiedź | „Cofnij”, jeśli jest co cofnąć, w innym wypadku „Otwórz czat”; „Zamknij” |
| Postęp | „Pokaż kroki”, „Zatrzymaj” |
| Pytanie o zgodę | „Pokaż pytanie”, „Nie” |

Zgody nie da się udzielić z powiadomienia. „Pokaż pytanie” otwiera okno z pełnym podglądem.

### Okno

| Kafelek | Co zawiera |
|---|---|
| **Działy**, lewa strona, na start ok. 1/3 szerokości | Dzisiaj, Dziennik, Rutyny, Ustawienia (w nich Moduły i Zgody) |
| **Dzisiaj** | co czeka na odpowiedź, rutyny, stan komputera, przypomnienia, ostatnie działania z „Cofnij” |
| **Czat**, prawa strona, ok. 2/3 | ciągła rozmowa podzielona na dni, wyszukiwanie, pole wiadomości, wskaźnik kontekstu |
| **Kroki**, nad czatem | tylko podczas zadania: postęp, lista kroków, „Zatrzymaj”, a na końcu „Cofnij” |

- **Rozmiary.** Możliwość zmiany jest ustalona, szczegóły to **Propozycja**. Uchwyt między działami a czatem zmienia ich szerokość, a uchwyt pod kafelkiem z krokami jego wysokość. Uchwyty działają myszą i strzałkami, a dwuklik przywraca rozmiar. Każdy kafelek w „Dzisiaj” może zająć połowę albo całą szerokość. V pamięta układ, a „Przywróć” w Ustawieniach wraca do początkowego. Żaden kafelek nie zwęża się tak, żeby tekst przestał być czytelny.
- Ikona w zasobniku pokazuje stan V i otwiera pasek. Zamknięcie okna niczego nie przerywa.
- Kafelek z krokami pojawia się od dwóch kroków wzwyż. „Otwórz Spotify” go nie potrzebuje.
- Po zakończeniu kafelek zostaje do następnego polecenia albo do zamknięcia, żeby dało się go przeczytać i użyć „Cofnij”.
- „Zatrzymaj” kończy po bieżącym kroku. To, co już zrobiono, można cofnąć.

Podgląd: [interfejs.svg](diagramy/interfejs.svg)

```plantuml
@startuml interfejs
!pragma layout smetana
skinparam shadowing false
hide empty description
title Przebieg polecenia w interfejsie
state "Schowany" as H
state "Wpisywanie\n(pasek lub okno)" as I
note right of I
  Enter w pasku chowa pasek.
  Dalszy przebieg pokazuje
  powiadomienie, a w oknie czat.
end note
state "Praca\nkafelek z krokami" as W
state "Pytanie o zgodę" as Q
state "Wynik" as R
[*] --> H
H --> I : skrót lub ikona
I --> H : Esc, skrót\nlub kliknięcie paska
I --> W : polecenie
W --> Q : działanie wymaga zgody
Q --> W : tak, tym razem\nlub zawsze
Q --> R : nie albo 5 minut\nbez odpowiedzi
W --> R : gotowe, błąd\nlub „Zatrzymaj”
R --> I : następne polecenie
R --> W : „Cofnij”
@enduml
```

Pasek i okno można schować w każdym stanie, a praca trwa dalej.

## 3. Zachowanie

**Komendy.** Znak `/` otwiera listę, którą zawężają kolejne litery. Na początek: `/cofnij`, `/streść`, `/nowy`, `/karta`, `/zgody`, `/dziennik`. Komendy działają bez modelu, poza `/streść`. Moduł mógłby zgłaszać własne komendy w `module.json`, co warto rozważyć przy pierwszym module, który tego potrzebuje.

**Kontekst.** Model pamięta tylko ograniczoną część rozmowy. Wskaźnik pokazuje, ile jej zajęto. Przy około 80% V sam streszcza starszą część i zaznacza to w czacie. Pełne wiadomości zostają do wglądu i wyszukiwania. `/nowy` zaczyna temat od czystego kontekstu w tej samej rozmowie. Próg trzeba dobrać pomiarem, a streszczenie nie może gubić czekających pytań ani kroków w toku. Nie zależą więc od niego: trzyma je rdzeń, a nie model.

**Pytanie o zgodę.** Pokazuje podgląd, np. „31 dokumentów do folderu Dokumenty”, a przyciski nazywają czynność: „Przenieś”, „Zawsze w tym folderze”, „Nie”. Ostrzeżenie w kolorze dostaje tylko to, czego nie da się cofnąć. `Enter` nigdy nie zatwierdza takiego działania, więc przypadkowe naciśnięcie nic nie zepsuje. Po 5 minutach pytanie wygasa jako odmowa.

**Tryb z kilku kroków.** „Czas na granie” pokazuje jedną listę. Każdy krok można pominąć, a zatwierdzoną listę zapisać jako rutynę. Przycisk „Cofnij” pod wynikiem cofa całą grupę oprócz kroków nieodwracalnych i mówi, czego nie przywrócił.

**Stała zgoda.** V działa od razu, ale zawsze pokazuje wynik. Zgodę odwołuje się w Ustawieniach, w części „Zgody”.

**Brak modelu.** Ikona i nagłówek czatu to pokazują. Polecenie, które wymaga modelu, dostaje odpowiedź z przyciskiem „Załaduj model”.

**Brak rdzenia.** V mówi, że nie ma połączenia, i próbuje je odzyskać. Przycisk „Uruchom rdzeń” wymaga, aby węzeł umiał uruchomić kontener. To nowe zadanie do zaplanowania.

**Podpowiedzi.** Najwyżej jedna naraz, nigdy w trakcie gry ani pełnego ekranu. „Nie teraz” ucisza ten sam temat na tydzień.

**Język.** Krótkie zdania, po fakcie zawsze to, co faktycznie zrobiono. Żart jest dozwolony po udanym zadaniu, nigdy w pytaniu o zgodę ani przy błędzie.

## 4. Moduły a interfejs

**Propozycja.** Moduł nie dostarcza kodu okna. Zwraca wynik w jednym z czterech kształtów, a okno umie je narysować: **tekst**, **lista**, **plan do zatwierdzenia**, **lista kroków**. Nieznany kształt pokazuje się jako tekst. Nazwa, opis i sieć w Ustawieniach, w części „Moduły”, pochodzą z `module.json`.

Dzięki temu głos w etapie 4 użyje tych samych wyników, tylko je odczyta.

## 5. Wygląd

- **Znak:** litera V z dwóch ramion. Stan ikony widać po kształcie, a nie tylko po kolorze: pełne ramiona to gotowość, pierścień to praca, kropka to pytanie, jedno puste ramię to brak modelu, dwa puste to brak rdzenia.
- **Tło:** ustalone. Ciemne, z bardzo lekkim przejściem w fiolet i kilkoma ledwo widocznymi gwiazdami. Gradient biegnie od `#12101F` przez `#191430` do `#2A1D49`.
- **Kolory:** jasny fiolet `#B3A9FF` dla głównej czynności i przycisku wysyłania, koralowy tylko dla tego, czego nie da się cofnąć, i dla czekającego pytania. Jasny wygląd zostaje jako opcja w ustawieniach.
- **Żywe tło:** ustalony pomysł, szczegóły do dopracowania. Gwiazdy stoją, gdy V czeka na polecenie, powoli płyną, gdy pracuje, a gdy pyta o zgodę, przy polu wiadomości rozbłyska jedna koralowa. Ruch zatrzymuje się, gdy okno jest niewidoczne albo działa gra, i wyłącza się, gdy Windows ma wyłączone animacje. Stan zawsze jest też opisany słowem.
- **Technika:** ustalone, że webowa. Propozycja: lekki program w Windows z [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/), który odpowiada za skrót, zasobnik, pasek i powiadomienia, a całą treść rysuje jeden wspólny interfejs webowy. Ten sam interfejs można później pokazać na innym urządzeniu. Wymaga to osobnej decyzji o dostępie z sieci domowej, bo dziś port działa tylko na `127.0.0.1`.
- **Dostępność:** wszystko da się obsłużyć klawiaturą, a przyciski mają podpisy.

## 6. Czego wymaga od rdzenia

Okno potrzebuje wiadomości wysyłanych przez rdzeń w chwili zdarzenia: postępu, pytania o zgodę, przypomnienia i zmiany stanu. Lista endpointów z [architektury](architektura.md) tego nie obejmuje. **Propozycja:** przesyłać je stałym połączeniem, które węzeł i tak utrzymuje z rdzeniem, więc bez nowego portu.

Dochodzą do tego: wczytywanie starszych wiadomości i wyszukiwanie w nich, streszczenia i zajętość kontekstu, postęp i zatrzymanie zadania z wielu kroków, a także przypomnienia, rutyny i włączanie modułów. Lista osobnych rozmów nie jest już potrzebna.

## 7. Podział na zadania etapu 2

**Propozycja**, do przeniesienia do [planu](plan.md) po zgodzie.

| Zadanie | Gotowe, gdy |
|---|---|
| Próba techniczna | pasek z WebView2 otwiera się skrótem w mniej niż 0,3 s, także po dłuższej przerwie, a zużycie pamięci jest zmierzone |
| Szybki pasek i zasobnik | polecenie z etapu 1 wpisane w pasku działa jak w konsoli, wynik przychodzi w powiadomieniu, logo otwiera okno, a schowanie paska niczego nie przerywa |
| Okno z czatem | ciągła rozmowa, wyszukiwanie, komendy i streszczanie działają, polecenia z paska trafiają do tej samej rozmowy, a rozmiary kafelków zostają po ponownym uruchomieniu |
| Kafelek z krokami | postęp widać na żywo, a zadanie da się zatrzymać i cofnąć |
| Pytanie o zgodę i cofanie | trzy odpowiedzi działają, schowanie okna nie gubi pytania, a „Cofnij” odwraca działanie |
| Działy: Dzisiaj, Dziennik, Ustawienia z modułami i zgodami | każdą zgodę da się odwołać, a nowy moduł pojawia się bez zmian w kodzie okna |
| Żywe tło i awarie | brak modelu i rdzenia mają własny komunikat, a okno samo wraca po odzyskaniu połączenia |

Przypomnienia dochodzą razem ze swoim modułem, a rutyny w etapie 3.

## 8. Otwarte pytania

Dostęp z innych urządzeń (U6) i pozostałe pytania są w [pytaniach](pytania.md).
