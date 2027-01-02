# Konwencja stylu

**Stan na 2027-01-02:** tokeny działają w programie, w pliku `src/ProjectV.Web/tokens.css`, z tymi samymi nazwami i wartościami co niżej. Ostateczny wygląd użytkownik właśnie ocenia.

**Ustalone** (2027-01-01): cały wygląd interfejsu opierają tokeny, czyli nazwane wartości kolorów, odstępów, pisma i ruchu. Przed każdą zmianą frontu najpierw sprawdza się tę konwencję ([0032](decyzje/0032-front-na-tokenach.md)). Układ i zachowanie opisuje [interfejs](interfejs.md).

Użytkownik przyjął też nazwy tokenów, uporządkowane skale i automatyczny test. Kolory pochodzą z makiety.

## 1. Zasady

1. Komponent używa tylko tokenów. Kolor, rozmiar pisma, odstęp, zaokrąglenie, cień, czas animacji i warstwa nie mają w nim wartości wpisanej ręcznie.
2. Wszystkie tokeny są w jednym pliku, `src/ProjectV.Web/tokens.css`.
3. Nazwa mówi, **do czego** token służy, a nie jak wygląda: `--color-accent`, a nie `--violet`.
4. Ciemny i jasny wygląd to dwa zestawy wartości tych samych nazw. Komponent nie wie, który jest włączony.
5. Nowy token powstaje dopiero wtedy, gdy żaden istniejący nie pasuje do zadania. Najpierw trafia do tego pliku, potem do kodu.
6. Ten sam element wygląda tak samo wszędzie. Zanim powstanie nowy, sprawdza się listę w części 4.
7. Wyjątki od zasady 1: `0`, `100%`, `auto`, `1px` obramowania, `2px` ramki akcentu i zaznaczenia klawiaturą, proporcje siatki oraz rozmiary zmieniane przez użytkownika uchwytem.

## 2. Kolory

| Token | Do czego | Ciemny | Jasny |
|---|---|---|---|
| `--color-bg` | tło okna | gradient 165°: `#12101F`, `#191430`, `#2A1D49` | gradient 165°: `#F7F4FF`, `#EEE8FF`, `#E0D6FB` |
| `--color-gap` | przyciemnienie między kafelkami | `rgba(3,2,9,.45)` | `rgba(70,45,150,.13)` |
| `--color-surface` | karta, pole, przycisk, powiadomienie | `#211C38` | `#FBFAFF` |
| `--color-hover` | element pod kursorem | `rgba(190,180,255,.09)` | `rgba(95,80,186,.1)` |
| `--color-text` | tekst główny | `#F1EEFB` | `#1E1930` |
| `--color-text-muted` | opis, data, podpis | `#B9B2D1` | `#5B5575` |
| `--color-border` | linie i obramowania | `#423B60` | `#CFC6EA` |
| `--color-accent` | jedyny kolor akcentu: wybrany dział, wiadomość użytkownika, przycisk główny i wysyłania, postęp, pasek kontekstu | `#7262D8` | `#7262D8` |
| `--color-on-accent` | tekst na akcencie | `#FFFFFF` | `#FFFFFF` |
| `--color-attention` | czekające pytanie, działanie nieodwracalne | `#FFA994` | `#A8321A` |
| `--color-attention-soft` | tło ostrzeżenia | `#47242C` | `#FBE9E4` |
| `--color-star` | gwiazdy i pył | `#D9D0FF` | `#7F70D0` |

Ustalone: wszystkie akcenty mają jeden wspólny fiolet, taki sam w ciemnym i jasnym wyglądzie, bez jaśniejszych i ciemniejszych odmian. Nie dominuje, bo pełne wypełnienie ma niewiele elementów. Jasny wygląd powtarza styl ciemnego: fioletowy gradient, przezroczyste kafelki, przyciemnione odstępy i gwiazdy. Pełne wypełnienie akcentem mają tylko przyciski główne, wysyłanie i włączone przełączniki. Wybrany dział i wiadomości użytkownika mają samą ramkę.

Gwiazdy tła mają osobny, spokojniejszy token. Gwiazda pulsująca przy pytaniu o zgodę jest perłowa: wypełnienie `--color-on-accent`, poświata `--color-star`, więc nie potrzebuje własnego.

Koralowy `--color-attention` jest zarezerwowany. Nie służy do ozdoby.

## 3. Pozostałe skale

Makieta ma kilka wartości pośrednich, np. pismo 13, 15, 17 i 22 px. W kodzie zastępuje je najbliższa wartość z tabeli.

| Grupa | Tokeny |
|---|---|
| Krój | `--font-ui`: Instrument Sans, zapasowo Segoe UI. Plik kroju jest częścią programu, bez pobierania z internetu |
| Pismo | `--text-sm` 14 px, `--text-md` 16 px, `--text-xl` 24 px |
| Grubość | `--weight-regular` 400, `--weight-strong` 600 |
| Odstępy | `--space-1` 4, `--space-2` 8, `--space-3` 12, `--space-4` 16, `--space-5` 24 px |
| Zaokrąglenia | `--radius-sm` 8 px przycisk, `--radius-md` 12 px karta, pole i szybki pasek, `--radius-lg` 16 px kafelek |
| Wielkość celu | `--size-control` 44 px, najmniejsza wysokość i szerokość elementu do kliknięcia. Wyjątek: szybki pasek i jego logo mają 36 px, bo pasek ma być mały. Przyciski ramki okna mają 44 na 36 px |
| Ruch | `--motion-fast` 150 ms reakcja przycisku, `--motion-pulse` 1,8 s pytanie, `--motion-drift` 12 s, w tyle najbliższa gwiazda przepływa przez okno podczas pracy V |
| Warstwy | `--layer-popup`: lista komend nad treścią okna. Gwiazdy i kafelki układa kolejność elementów, a powiadomienie jest osobnym oknem |

Gdy Windows ma wyłączone animacje, tokeny ruchu mają wartość `0`.

## 4. Wspólne elementy

| Element | Zasada |
|---|---|
| Przycisk zwykły | `--color-surface`, obramowanie, `--radius-sm`, `--size-control` |
| Przycisk główny | `--color-accent`; najwyżej jeden w karcie |
| Wybrany dział lub filtr | ramka 2px `--color-accent`, bez wypełnienia, tekst `--color-text`. Niewybrany dział nie ma ramki |
| Przycisk z ikoną | kwadrat `--size-control`, wygląd zwykłego przycisku. Nazwa pokazuje się po najechaniu i jest czytana przez czytnik ekranu |
| Kafelek | klasa `.tile`: tło okna, obramowanie, `--radius-lg`, wnętrze `--space-4`. Zasady są niżej |
| Układ kafelków | klasa `.tiles`: odstęp `--space-3` między kafelkami i od krawędzi okna, przyciemniony `--color-gap` |
| Uchwyt | klasa `.divider`: leży w odstępie między dwoma kafelkami i nie zajmuje własnego miejsca |
| Przycisk ramki okna | bez tła i obramowania, ikona 12 px w `--color-text-muted`; po najechaniu tło `--color-hover` i ikona `--color-text`, także przy zamykaniu |
| Pasek przewijania | bez strzałek i toru, uchwyt o grubości `--space-1` w `--color-border`, po najechaniu `--color-text-muted`; chwyta się go na szerokości `--space-3`. Gdy przewija się cały układ kafelków, pasek leży na wewnętrznym odstępie kafelków (`scroller.js`), więc ich nie zwęża |
| Karta z pytaniem | pełne tło `--color-surface`; przyciski zawsze w kolejności: wykonaj, zawsze, nie |
| Wiersz listy | tytuł, pod nim opis `--color-text-muted`, przycisk po prawej, linia między wierszami |
| Wiadomość | użytkownik po prawej w dymku bez wypełnienia, z ramką 2px `--color-accent` i tekstem `--color-text`, V po lewej ze znakiem i bez dymku |
| Pole formularza | podpis nad polem, `--color-surface`, obramowanie, `--radius-sm`, `--size-control` |
| Pole wyboru | kwadrat `--space-4`; zaznaczone ma tło `--color-accent` i znak w `--color-on-accent`. Klika się też podpis |
| Pole pisania | pełne tło, `--radius-lg`, przycisk wysyłania po prawej |
| Powiadomienie | pełne tło, treść i przyciski jak w karcie z pytaniem |

**Wszystko w oknie jest kafelkiem.** Ustalone 2027-01-02:

1. Nowa rzecz w oknie jest osobnym kafelkiem (`.tile` w układzie `.tiles`) albo wchodzi do kafelka, który już jest. Poza kafelkami leżą tylko ramka okna i uchwyty.
2. Odstępy daje układ. Kafelek nie ma własnego marginesu ani nie rysuje przerwy, więc nowy od razu stoi w równym odstępie od sąsiadów i od krawędzi okna.
3. Długa treść przewija się wewnątrz kafelka. Wyjątkiem jest „Dzisiaj”, które ma wiele kafelków i przewija się w całości.

Zasad pilnują testy w `StyleTests.cs`: nie przejdą, gdy coś w `window.html` leży luzem albo gdy przerwę rysuje inny plik niż `elements.css`.

Szybki pasek i gwiezdny pył opisuje [interfejs](interfejs.md). Ich ostateczny wygląd użytkownik ocenia w działającym programie.

## 5. Dostępność

- Tekst ma kontrast co najmniej 4,5 : 1 z tłem, w obu wyglądach.
- Zaznaczenie klawiaturą jest zawsze widoczne. Ma kolor `--color-text`, żeby odróżniało się od ramek w kolorze akcentu.
- Postęp i zajętość kontekstu podaje też liczba, bo pasek w kolorze akcentu ma niski kontrast.
- Kolor nie jest jedyną informacją. Towarzyszy mu słowo albo kształt.

## 6. Sprawdzanie

Automatyczny test przy każdym pull requeście odrzuca kolor, rozmiar i czas wpisane poza `tokens.css` oraz tokeny, których brakuje w jednym z wyglądów. Dzięki temu konwencji pilnuje kod, a nie pamięć.
