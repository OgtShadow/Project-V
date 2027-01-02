# Interfejs

**Stan na 2027-01-02:** pasek, okno, powiadomienia i kolejka z etapu 2 są zbudowane i działają na `main`. Użytkownik właśnie je ogląda, więc wygląd, pył i wybory oznaczone jako **Propozycja** czekają na jego potwierdzenie. Dział „Rutyny”, szerokość kafelków i wyłączanie modułów (zadanie 3.4) są na gałęzi i czekają na próbę w Windows. Wyniki testów są w [planie](plan.md).

**Ustalone** (2027-01-01, po dyskusji):

- główny sposób pracy to **szybki pasek** otwierany skrótem klawiszowym. Służy tylko do pisania, znika po kliknięciu, a kliknięcie logo otwiera okno. Rośnie razem z tekstem, a jego prawa strona rozpływa się w gwiezdnym pyle;
- pełne okno jest **kafelkowe**: po lewej działy i ekran „Dzisiaj”, po prawej, na większej części, **jeden ciągły czat**;
- kafelki można **poszerzać i zwężać**;
- polecenia można **kolejkować**;
- „Zgody” i „Moduły” są częścią **Ustawień**;
- czat obsługuje **komendy** i **sam zarządza kontekstem**;
- gdy V wykonuje kroki, czat dzieli się w poziomie i pojawia się **kafelek z krokami**;
- tło jest ciemne, lekko fioletowe ([0020](decyzje/0020-ciemny-wyglad.md)), i **reaguje na to, co robi V**;
- interfejs powstaje w **technologii webowej** wewnątrz programu dla Windows.

Układ opisuje decyzja [0023](decyzje/0023-szybki-pasek-i-kafelki.md), która zastąpiła wcześniejsze okno z listą rozmów, pasek doprecyzowuje decyzja [0025](decyzje/0025-pasek-tylko-do-pisania.md), a technologię decyzja [0024](decyzje/0024-interfejs-webowy.md). Szczegóły paska, powiadomień, kafelków i kolejki użytkownik przyjął 2027-01-01. To, co jeszcze nie jest przyjęte, ma oznaczenie **Propozycja**.

Do projektu powstała klikalna makieta. Jest prywatna i leży poza repozytorium.

## 1. Z czego wynika projekt

| Ustalone | Skutek w interfejsie |
|---|---|
| Przed działaniem nieodwracalnym V pyta, a zgodę można nadać na stałe ([0012](decyzje/0012-stale-zgody.md)) | pytanie pokazuje dokładnie, co się stanie, i ma trzy odpowiedzi |
| Wszystko jest w dzienniku, a działania odwracalne mają osobny ([0007](decyzje/0007-dwa-dzienniki.md)) | „Cofnij” jest przy wyniku i w dzienniku |
| Podstawy działają bez modelu ([0010](decyzje/0010-podstawy-bez-modelu.md)) | okno działa dalej i mówi, czego teraz nie zrobi |
| Moduły są niezależne ([0005](decyzje/0005-system-modulow.md)) | moduł nie ma własnych okien, więc nowy nie wymaga zmian w interfejsie |
| Zgodę nadaje tylko użytkownik | przyciski zgody są w oknie i powiadomieniu V, a model ich nie naciśnie |

## 2. Pasek i okno

### Szybki pasek

Skrót `Win + Alt + V` (ustalony) otwiera pasek nad bieżącym programem. `Win + V` odpadł, bo [otwiera w Windowsie historię schowka](https://support.microsoft.com/en-us/help/4101165/accessories-keyboard-shortcuts). Skrót da się zmienić w ustawieniach, bo Microsoft [zastrzega skróty z klawiszem Windows dla systemu](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) i przyszła wersja może go zająć.

- **Tylko pisanie.** Pasek to logo i pole tekstowe. Nie ma w nim odpowiedzi ani listy kroków. Jedyny wyjątek to czekające pytanie o zgodę, opisane niżej.
- **Zmienna szerokość.** Ustalone: pasek nie ma stałej szerokości ani prawej krawędzi. Rozmywa się z prawej w gwiezdny pył, a miejsca przybywa wraz z pisaniem.
- **Mały.** Ustalone 2027-01-02 po obejrzeniu programu: pasek ma być o około połowę mniejszy niż w pierwszej wersji. Ma 36 px wysokości zamiast 68, pismo `--text-sm`, a rozmyta część i pył są krótsze w tej samej proporcji.
- **Szczegóły wzrostu.** Lewa krawędź stoi w miejscu, więc początek tekstu nie skacze. Pusty pasek mieści podpowiedź, a po skasowaniu tekstu znów się skraca. Tekst nigdy nie wchodzi w rozmytą część. Przy ok. 3/4 szerokości ekranu pasek przestaje rosnąć, a początek tekstu znika za miękkim przejściem z lewej.
- **Pył.** Jest jasny na pasku, a fioletowy poza nim, żeby było go widać także nad białym programem. Lekko migocze, a przy wyłączonych animacjach w Windows stoi. Każda drobina porusza się osobno, odrywa się od krawędzi i gaśnie, a pisanie lekko ją popycha.
- **Kliknięcie chowa pasek**, tak samo jak `Esc` i ponowny skrót. Gdy w polu jest już tekst, kliknięcie w niego tylko przesuwa kursor, żeby dało się poprawić literówkę.
- **Kliknięcie logo otwiera okno** z tą samą rozmową.
- **Przesuwanie.** Ustalone 2027-01-02: pasek przesuwa się po ekranie, przeciągając logo, a V pamięta to miejsce, także po ponownym uruchomieniu. **Propozycja, szczegóły:**
  - miejsce jest zapisane jako część ekranu, więc na każdym monitorze wypada podobnie. Pasek nadal otwiera się na tym ekranie, na którym jest mysz, i nie da się go wysunąć poza krawędź;
  - blisko prawej krawędzi pasek rośnie w lewo, żeby zmieścił się cały tekst i pytanie o zgodę;
  - krótkie kliknięcie logo nadal otwiera okno, a wpisany tekst zostaje po przesunięciu;
  - „Przywróć” w wierszu „Układ” w Ustawieniach wraca też do zwykłego miejsca paska.
- `Enter` wysyła polecenie i też chowa pasek.
- **Zgoda z klawiatury.** Ustalone 2027-01-02: gdy V czeka na zgodę, `Win + Alt + V`, a potem `Enter` ją daje. **Propozycja**, jak to działa:
  - zamiast „Napisz do V” pasek pokazuje treść pytania i klawisz, np. „Przeniesienie plików z folderu Pobrane. Enter: Przenieś”, oraz pulsującą gwiazdę;
  - zgoda dotyczy tylko tego pytania i tylko tego razu. Stałą zgodę i odmowę daje się w powiadomieniu albo w oknie, a `Esc` tylko chowa pasek;
  - gdy czeka kilka pytań, pasek pokazuje to samo co powiadomienie: najpierw z bieżącego zadania, potem z kolejki. Następne widać po ponownym otwarciu;
  - wpisanie tekstu chowa pytanie, a `Enter` wysyła wtedy zwykłe polecenie. Zachowany szkic nie pojawia się, dopóki pytanie czeka, żeby `Enter` nie wysłał go zamiast zgody. Wraca po odpowiedzi;
  - przy tym, czego nie da się cofnąć, pasek dopisuje „Tego może się nie dać cofnąć”. Wystarcza jeden `Enter`, bo inaczej skrót nie działałby tak, jak ustalono, przy najczęstszym pytaniu: o zamknięcie programu;
  - liczy się tylko `Enter` naciśnięty po pokazaniu pytania. Przytrzymany klawisz ani pytanie, które przyszło przy otwartym pasku w ostatniej pół sekundy, nie daje zgody;
  - gdy pytanie zniknie, bo wygasło lub odpowiedziano na nie gdzie indziej, pasek wraca do pisania, a `Enter` przy pustym polu nic nie robi.

### Powiadomienia

Po schowaniu paska odpowiedź, postęp i pytanie o zgodę pokazuje powiadomienie w rogu ekranu. **Ustalone:** zgody można udzielić wprost z powiadomienia, a kliknięcie w samo powiadomienie otwiera okno.

| Powiadomienie | Treść | Przyciski |
|---|---|---|
| Pytanie o zgodę | czynność, skrócony podgląd i to, czy da się ją cofnąć | nazwa czynności (np. „Przenieś”), stała zgoda, „Nie” |
| Postęp | bieżący krok | „Zatrzymaj” |
| Odpowiedź | wynik | „Cofnij”, jeśli jest co cofnąć; „Zamknij” |

Pytanie czeka na odpowiedź do wygaśnięcia i nie przejmuje klawiatury, więc `Enter` pisany w innym programie niczego nie zatwierdzi. Gdy podgląd się nie mieści, powiadomienie podaje liczby, a pełną listę pokazuje okno.

### Okno

| Kafelek | Co zawiera |
|---|---|
| **Działy**, lewa strona, na start ok. 1/3 szerokości | Dzisiaj, Dziennik, Rutyny, Ustawienia (w nich Moduły, Zgody i stan komputera: dysk, karta, „Zwolnij kartę”) |
| **Dzisiaj** | rutyny, „Nadchodzi”, „Ostatnio zrobione” z „Cofnij”; „Czeka na Ciebie” tylko wtedy, gdy V o coś pyta |
| **Czat**, prawa strona, ok. 2/3 | ciągła rozmowa podzielona na dni, pole wiadomości, wskaźnik kontekstu |
| **Kroki**, nad czatem | tylko podczas zadania: postęp, lista kroków, „Zatrzymaj”, na końcu „Cofnij” |
| **Kolejka**, nad czatem | osobny kafelek, tylko gdy coś czeka: lista poleceń, zmiana kolejności, usuwanie, „Wstrzymaj”. Gdy trwa zadanie, stoi obok kroków, a bez zadania zajmuje całą szerokość |

- **Zatrzymanie i wstrzymanie.** Ustalone: to przyciski z samymi ikonami, jeden obok drugiego. „Zatrzymaj” (kwadrat) stoi na końcu kafelka z krokami, a „Wstrzymaj kolejkę” (dwie kreski, po wstrzymaniu trójkąt) na początku kafelka z kolejką.
- **Zasada podziału.** Prawa strona to „teraz”: rozmowa, kroki i kolejka. Lewa to „przed” i „po”: co uruchomić, co nadchodzi i co już zrobiono. Dzięki temu nic nie powtarza się po obu stronach, a pusty kafelek nie zajmuje miejsca. Ostatni kafelek wypełnia wolną wysokość.
- **Rozmiary.** Uchwyt między działami a czatem zmienia ich szerokość, a uchwyt pod kafelkiem z krokami jego wysokość. Uchwyty działają myszą i strzałkami, a dwuklik przywraca rozmiar. Każdy kafelek w „Dzisiaj” może zająć połowę albo całą szerokość. V pamięta układ, a „Przywróć” w Ustawieniach wraca do początkowego. Żaden kafelek nie zwęża się tak, żeby tekst przestał być czytelny.
- **Stan po zadaniu 2.6 (Propozycja).** Były trzy działy: Dzisiaj, Dziennik i Ustawienia. Od zadania 3.4 są też Rutyny. Ustawienia to jedna strona bez podstron: Zgody, Pamięć (od zadania 3.2), Komputer, Rozmowa (limit), Kopia zapasowa (od zadania 3.13), Okno (także jasny lub ciemny wygląd) i Moduły.
- **Rutyny, zadanie 3.4 (Propozycja).**
  - Lista pokazuje nazwę, liczbę kroków i to, czy jest stała zgoda. Po rozwinięciu widać kroki. Odznaczony krok V tym razem pominie.
  - „Uruchom” wysyła zwykłe polecenie, np. „tryb pracy bez kroku 2”, więc rutyna czeka na swoją kolej i widać ją w rozmowie.
  - W edytorze są nazwa, własne zdania i kroki. Krok można dodać, przesunąć wyżej, usunąć albo oznaczyć „Zawsze pytaj o ten krok”. Kroki wybiera się z tego, co V ostatnio zrobił. Gdy czegoś tam nie ma, wystarczy raz wydać zwykłe polecenie.
  - Od zadania 3.6 edytor ma też dni i godzinę. Bez zaznaczonych dni rutyna rusza tylko na polecenie. Porę widać na liście rutyn, a najbliższe uruchomienie w „Nadchodzi”.
  - „Usuń rutynę” wymaga drugiego kliknięcia, bo usunięcia nie da się cofnąć.
  - W „Dzisiaj” każda rutyna ma przycisk, a kafelek znika, gdy nie ma żadnej. Rutyna, która potrzebuje słowa, np. „tryb gry”, wpisuje swój początek do pola, a użytkownik dopisuje grę.
- **Szerokość kafelków, zadanie 3.4 (Propozycja).** Przycisk w rogu kafelka w „Dzisiaj” przełącza połowę i całą szerokość. Połowa, która nie ma pary albo byłaby zbyt wąska do czytania, sama zajmuje cały wiersz.
- **Wyłączanie modułów, zadanie 3.4 (Propozycja).** Każdy moduł w Ustawieniach ma przycisk „Wyłącz” lub „Włącz”. Skutki opisuje [architektura](architektura.md#wyłączanie-modułów).
- Ikona w zasobniku pokazuje stan V i otwiera pasek. Zamknięcie okna niczego nie przerywa.
- **Czat nie ma górnego paska.** Ustalone: znikają z niego logo, opis stanu i przycisk „Schowaj”, a całą wysokość dostaje rozmowa. Okno chowa się klawiszem `Esc` i przyciskiem zamykania, a rozmowę przeszukuje komenda `/szukaj`, która zawęża ją już podczas pisania.
- **Własna ramka okna.** Ustalone 2027-01-02: zamiast paska tytułu z Windows okno ma własne przyciski minimalizowania, maksymalizowania i zamykania oraz własny, cienki pasek przewijania bez strzałek. **Propozycja, szczegóły:**
  - Trzy przyciski stoją w prawym górnym rogu, bez nazwy i logo. Leżą w odstępie nad kafelkami, więc rozmowa nic nie traci.
  - Okno przesuwa się, chwytając wolne miejsce obok przycisków, na całej szerokości okna. Podwójne kliknięcie maksymalizuje, a prawy przycisk myszy otwiera menu okna.
  - Zamknięcie tylko chowa okno, a V działa dalej w zasobniku. Dlatego przycisk nie jest czerwony, a podpowiedź mówi to wprost.
  - Cień, rozciąganie za krawędzie, przyciąganie i skróty `Win` ze strzałkami zostają takie jak w innych programach. Może nie pokazywać się tylko podgląd układów Windows 11 po najechaniu na przycisk maksymalizowania. Układy otwiera wtedy `Win + Z`.
- **Zanikanie u góry.** Ustalone: starsze wiadomości przy górnej krawędzi czatu łagodnie zanikają, zamiast być ucięte. Po przewinięciu do samego początku pierwsza wiadomość jest w pełni czytelna.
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

**Kolejka poleceń.** Ustalone: polecenia można ustawiać w kolejce ([0027](decyzje/0027-kolejka-i-wygoda-pisania.md)). Zasady:

- Gdy V pracuje albo czeka na zgodę, kolejne polecenie z wieloma krokami staje w kolejce. Działa to tak samo z paska i z okna, a V potwierdza miejsce w kolejce.
- Krótkie polecenia, np. „otwórz Spotify”, pytania i komendy po `/` wykonują się od razu, poza kolejką.
- Zadania idą po jednym. Kolejność można zmienić, a każde polecenie usunąć. Kolejkę można wstrzymać i wznowić, a pokazuje ją `/kolejka`.
- **O zgodę V pyta już przy dodawaniu do kolejki**, żeby nie utknąć, gdy użytkownika nie ma przy komputerze. Zgoda dotyczy tylko tego jednego zadania i planu, który pokazano. Tuż przed startem V sprawdza plan jeszcze raz i pyta ponownie tylko wtedy, gdy coś się zmieniło, np. przybyło plików.
- Odmowa lub wygaśnięcie pytania pomija to zadanie, a kolejka idzie dalej.
- Zadanie, które wciąż czeka na odpowiedź, gdy przyjdzie jego kolej, przepuszcza następne.
- Kolejka pokazuje przy każdym zadaniu, czy zgoda już jest, czy V jeszcze o nią zapyta, czy nie jest potrzebna. Część planów da się ułożyć dopiero w trakcie, bo następny krok zależy od wyniku poprzedniego.
- „Zatrzymaj” przerywa bieżące zadanie i wstrzymuje kolejkę, bo zwykle znaczy, że coś poszło nie tak. Błąd zadania jej nie wstrzymuje, chyba że następne polecenie z niego korzysta.
- Powiadomienie o postępie podaje, ile zadań czeka i które jest następne, a po ostatnim podsumowuje całość.
- „Cofnij” działa na każde zadanie osobno.
- Kolejkę trzyma rdzeń, więc schowanie okna jej nie przerywa. Po ponownym uruchomieniu komputera kolejka jest wstrzymana i czeka na „Wznów”. Zadanie przerwane w połowie nigdy nie rusza od nowa samo, bo część kroków mogła się już wykonać.

**Pisanie w pasku i w czacie.** Ustalone:

- **Szkic:** schowanie paska nie kasuje tekstu. Wraca po ponownym otwarciu, a kliknięcie logo przenosi go do okna.
- **Strzałka w górę** przywołuje poprzednie polecenia, a strzałka w dół wraca do szkicu.
- **Podpowiadanie końcówki:** od dwóch liter pasek pokazuje na szaro dalszy ciąg, a `Tab` go dopisuje. Podpowiedzi pochodzą z historii, rutyn i komend, bez modelu.

**Cisza w grze.** Ustalone: w pełnym ekranie odpowiedzi i podpowiedzi czekają do wyjścia z gry. Przechodzą tylko pytania o zgodę, bo wygasają po 5 minutach. Pełny ekran rozpoznaje Windows, więc cisza obejmuje też film i prezentację. Przypomnienia również czekają. Od zadania 3.7 przechodzą też powiadomienia, które mają sens tylko przez chwilę, np. „za minutę komputer się wyłączy” (**Propozycja**). Potem znikają same. Takie powiadomienie nie czeka też na wolny róg: zajmuje miejsce odpowiedzi albo zwykłego powiadomienia, a ono potem wraca. Po wyjściu z gry wszystkie odpowiedzi przychodzą w jednym powiadomieniu.

**Komendy.** Znak `/` otwiera listę, którą zawężają kolejne litery. Na początek: `/cofnij`, `/streść`, `/nowy`, `/kolejka`, `/karta`, `/szukaj`, `/zgody`, `/dziennik`. Komendy działają bez modelu, poza `/streść`. Moduł mógłby zgłaszać własne komendy w `module.json`, co warto rozważyć przy pierwszym module, który tego potrzebuje.

**Kontekst.** Model pamięta tylko ograniczoną część rozmowy. Wskaźnik pokazuje, ile jej zajęto. Przy około 80% V sam streszcza starszą część i zaznacza to w czacie. Pełne wiadomości zostają do wglądu i wyszukiwania, dopóki mieszczą się w limicie miejsca. `/nowy` zaczyna temat od czystego kontekstu w tej samej rozmowie. Próg trzeba dobrać pomiarem, a streszczenie nie może gubić czekających pytań ani kroków w toku. Nie zależą więc od niego: trzyma je rdzeń, a nie model.

**Pytanie o zgodę.** Pokazuje podgląd, np. „31 dokumentów do folderu Dokumenty”, a przyciski nazywają czynność: „Przenieś”, „Zawsze w tym folderze”, „Nie”. Ostrzeżenie w kolorze dostaje tylko to, czego nie da się cofnąć. W powiadomieniu i oknie `Enter` nigdy nie zatwierdza takiego działania, więc przypadkowe naciśnięcie nic nie zepsuje. Robi to tylko w pasku otwartym skrótem, który pokazuje pytanie. Po 5 minutach pytanie wygasa jako odmowa.

**Tryb z kilku kroków.** „Czas na granie” pokazuje jedną listę. Każdy krok można pominąć, a zatwierdzoną listę zapisać jako rutynę. Przycisk „Cofnij” pod wynikiem cofa całą grupę oprócz kroków nieodwracalnych i mówi, czego nie przywrócił.

**Stała zgoda.** V działa od razu, ale zawsze pokazuje wynik. Zgodę odwołuje się w Ustawieniach, w części „Zgody”. Gdy stałej zgody nie da się nadać, pytanie nie pokazuje przycisku „Zawsze”.

**Pamięć (Propozycja, zadanie 3.2).** Ustawienia mają między „Zgody” i „Komputer” listę faktów, które V zapamiętał. Wiersz to treść faktu, pod nią data, a po prawej zwykły przycisk „Usuń”. Pusta lista mówi, jak coś zapamiętać.

**Brak modelu.** Pokazują to ikona i podpis pod polem wiadomości. Gdy trwa dłużej niż 3 sekundy, nad polem pojawia się karta z wyjaśnieniem i przyciskiem „Uruchom Ollamę”. Zastępuje on „Załaduj model”, bo działająca Ollama sama wczytuje model przy poleceniu.

**Brak rdzenia.** Taka sama karta mówi, że nie ma połączenia, a okno samo wraca, gdy rdzeń znów odpowiada. **Propozycja:** przycisk uruchamia Docker Desktop, a kontener rdzenia wstaje wtedy sam. Nie pomoże to, gdy ktoś zatrzymał sam kontener. Oba przyciski widać tylko wtedy, gdy program jest zainstalowany w zwykłym miejscu.

**Podpowiedzi.** Najwyżej jedna naraz, nigdy w trakcie gry ani pełnego ekranu. „Nie teraz” ucisza ten sam temat na tydzień. Zbudowane w zadaniu 3.8: głównym przyciskiem jest to, co V proponuje, a obok stoi „Nie teraz”. Tak samo wygląda pytanie o spóźnioną rutynę. Całość wyłącza się w Ustawieniach.

**Limit miejsca na czaty.** Ustalone ([0029](decyzje/0029-limit-miejsca-na-zapisy.md)): limit ustawia się w Ustawieniach, a na start ma 1 GB. Po jego osiągnięciu V sam usuwa najstarsze czaty i tylko je. Zgody, pamięć, rutyny i wszystko inne usuwa wyłącznie użytkownik. Ustawienia pokazują limit i to, ile czaty już zajmują. Dzieje się to po cichu: V nie uprzedza o zbliżaniu się do limitu i nie pyta o zgodę, także po jego zmniejszeniu. Tak starych rozmów i tak nie ma w kontekście, więc bieżąca rozmowa działa bez zmian. Usuniętych czatów nie znajdzie już tylko `/szukaj`. Szczegóły opisuje [architektura](architektura.md#przechowywanie).

**Kopia zapasowa (Propozycja, zadanie 3.13).** Ustawienia mają między „Rozmowa” i „Podpowiedzi” wybór folderu, „Zrób teraz”, „Wyłącz” i listę kopii. Każda kopia ma datę, rozmiar i przycisk „Przywróć”, który przed działaniem pyta „Na pewno przywrócić?”. Działanie opisuje [architektura](architektura.md#kopia-zapasowa).

**Język.** Krótkie zdania, po fakcie zawsze to, co faktycznie zrobiono. Żart jest dozwolony po udanym zadaniu, nigdy w pytaniu o zgodę ani przy błędzie.

## 4. Moduły a interfejs

**Ustalone.** Moduł przede wszystkim wykonuje zadania, np. przenosi pliki. Nie dostarcza kodu okna, tylko mówi, co chce zrobić, co robi i co zrobił, w jednym z czterech kształtów, które okno umie narysować: **plan do zatwierdzenia** przed zadaniem, **lista kroków** w trakcie, **tekst** albo **lista** jako wynik. Nieznany kształt pokazuje się jako tekst. Nazwa, opis i sieć w Ustawieniach, w części „Moduły”, pochodzą z `module.json`.

Dzięki temu głos w etapie 4 użyje tych samych wyników, tylko je odczyta.

## 5. Wygląd

Kolory, pismo, odstępy i ruch są zapisane jako tokeny w [konwencji stylu](styl.md). Ustalone: front korzysta tylko z nich, a konwencję sprawdza się przed każdą zmianą.

- **Znak:** litera V z dwóch ramion. Stan ikony widać po kształcie, a nie tylko po kolorze: pełne ramiona to gotowość, pierścień to praca, kropka to pytanie, jedno puste ramię to brak modelu, dwa puste to brak rdzenia.
- **Tło:** ustalone. Ciemne, z bardzo lekkim przejściem w fiolet i drobnymi gwiazdami. Gradient biegnie od `#12101F` przez `#191430` do `#2A1D49`.
- **Kafelki:** ustalone. Każdy jest osobnym, zaokrąglonym obiektem z odstępem 12 px od sąsiadów i od krawędzi okna (od 2027-01-02), a każda nowa rzecz jest kafelkiem albo częścią kafelka ([styl](styl.md#4-wspólne-elementy)). Gwiazdy widać także pod rozmową i listami, a lekko przyciemnione są odstępy. Przyciemnienie ma około 45%, a karty z pytaniem, pole wiadomości i powiadomienia zostają pełne, żeby tekst był czytelny. Jasny wygląd ma ten sam układ: jasnofioletowy gradient, przezroczyste kafelki i fioletowe gwiazdy.
- **Kolory:** jeden fiolet `#7262D8` dla wszystkich akcentów, od wybranego działu po pasek kontekstu (wybrany dział i wiadomości użytkownika mają samą ramkę, bez wypełnienia), koralowy tylko dla tego, czego nie da się cofnąć, i dla czekającego pytania. Jasny wygląd zostaje jako opcja w ustawieniach.
- **Żywe tło:** ustalone. Gwiazdy zawsze lekko płyną i migoczą, każda w swoim rytmie, a gdy V pracuje, płyną wyraźnie szybciej. Po pracy wytracają prędkość stopniowo, przez kilka sekund (zmiana z 2027-01-02; wcześniej w spoczynku prawie stały). W spoczynku okno rysuje je tylko 10 razy na sekundę, bo płynny ruch zajmował około 10% karty graficznej. Gdy pyta o zgodę, przy polu wiadomości i w powiadomieniu wyraźnie pulsuje jedna perłowa gwiazda: rośnie i świeci szeroką poświatą w kolorze gwiazd (zmiana z 2027-01-02; wcześniej była fioletowa). W jasnym wyglądzie perłę widać dzięki fioletowej poświacie. Ruch zatrzymuje się, gdy okno jest niewidoczne albo działa gra, i wyłącza się, gdy Windows ma wyłączone animacje. Stan widać też bez animacji: w kafelku z krokami, na karcie z pytaniem, a brak modelu w podpisie pod polem wiadomości.
- **Technika:** ustalone, że webowa. **Propozycja, tak zbudowano:** lekki program w Windows z [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/) odpowiada za skrót, zasobnik, pasek i powiadomienia, a całą treść rysuje jeden wspólny interfejs webowy. Ten sam interfejs można później pokazać na innym urządzeniu. Wymaga to osobnej decyzji o dostępie z sieci domowej, bo dziś port działa tylko na `127.0.0.1`.
- **Przezroczysta krawędź paska:** próba techniczna się udała, więc pasek też rysuje interfejs webowy, a wariant awaryjny nie był potrzebny. Pomiary są w [architekturze](architektura.md#próba-szybkiego-paska).
- **Dostępność:** wszystko da się obsłużyć klawiaturą, a przyciski mają podpisy.

## 6. Czego wymaga od rdzenia

Okno dostaje od rdzenia wiadomości w chwili zdarzenia: postęp, pytanie o zgodę, przypomnienie i zmianę stanu. Idą własnym stałym połączeniem okna z rdzeniem (`/events`), na tym samym porcie i z tym samym tokenem. Szczegóły opisuje [architektura](architektura.md).

Okno korzysta też z wczytywania starszych wiadomości i wyszukiwania w nich, streszczeń i zajętości kontekstu, postępu i zatrzymania zadania z wielu kroków, kolejki poleceń i przypomnień. Od zadania 3.4 korzysta też z rutyn i włączania modułów. Lista osobnych rozmów nie jest już potrzebna.

## 7. Podział na zadania etapu 2

Zadania i warunki ich ukończenia są w [planie](plan.md), w etapie 2. Przypomnienia dochodzą razem ze swoim modułem, a rutyny w etapie 3.

## 8. Otwarte pytania

**Odłożone na po etapie 2:** pasek wie, co zaznaczono. „Przetłumacz to” działałoby na zaznaczonym tekście lub pliku, odczytanym tylko w chwili otwarcia paska, nigdy w tle.

Dostęp z innych urządzeń (U6) i pozostałe pytania są w [pytaniach](pytania.md).
