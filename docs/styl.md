# Konwencja stylu

**Stan:** wartości z makiety, na etap 2. Nic z tego pliku nie jest jeszcze zbudowane.

**Ustalone** (2027-01-01): cały wygląd interfejsu opierają tokeny, czyli nazwane wartości kolorów, odstępów, pisma i ruchu. Przed każdą zmianą frontu najpierw sprawdza się tę konwencję ([0032](decyzje/0032-front-na-tokenach.md)). Układ i zachowanie opisuje [interfejs](interfejs.md).

Nazwy tokenów, uporządkowane skale i sposób sprawdzania to **Propozycja**. Kolory i kierunek wyglądu pochodzą z makiety obejrzanej przez użytkownika.

## 1. Zasady

1. Komponent używa tylko tokenów. Kolor, rozmiar pisma, odstęp, zaokrąglenie, cień, czas animacji i warstwa nie mają w nim wartości wpisanej ręcznie.
2. Wszystkie tokeny są w jednym pliku, `tokens.css`. Jego miejsce w repozytorium ustali zadanie 2.1, razem z resztą frontu.
3. Nazwa mówi, **do czego** token służy, a nie jak wygląda: `--color-accent`, a nie `--violet`.
4. Ciemny i jasny wygląd to dwa zestawy wartości tych samych nazw. Komponent nie wie, który jest włączony.
5. Nowy token powstaje dopiero wtedy, gdy żaden istniejący nie pasuje do zadania. Najpierw trafia do tego pliku, potem do kodu.
6. Ten sam element wygląda tak samo wszędzie. Zanim powstanie nowy, sprawdza się listę w części 4.
7. Wyjątki od zasady 1: `0`, `100%`, `auto`, `1px` obramowania, proporcje siatki oraz rozmiary zmieniane przez użytkownika uchwytem.

## 2. Kolory

| Token | Do czego | Ciemny | Jasny |
|---|---|---|---|
| `--color-bg` | tło okna | gradient 165°: `#12101F`, `#191430`, `#2A1D49` | gradient 165°: `#ECEAFB`, `#DCD8F6` |
| `--color-gap` | przyciemnienie między kafelkami | `rgba(3,2,9,.45)` | brak |
| `--color-tile` | kafelek | przezroczysty | `rgba(255,255,255,.9)` |
| `--color-surface` | karta, pole, przycisk, powiadomienie | `#211C38` | `#FFFFFF` |
| `--color-hover` | element pod kursorem | `rgba(190,180,255,.09)` | `#F1F1F6` |
| `--color-text` | tekst główny | `#F1EEFB` | `#1B1A22` |
| `--color-text-muted` | opis, data, podpis | `#B9B2D1` | `#5D5B6B` |
| `--color-border` | linie i obramowania | `#423B60` | `#DCDBE6` |
| `--color-accent` | główna czynność, postęp, zaznaczenie klawiaturą | `#B3A9FF` | `#3A3FD6` |
| `--color-on-accent` | tekst na akcencie | `#1A1433` | `#FFFFFF` |
| `--color-accent-soft` | wiadomość użytkownika, wybrany dział | `#3A3168` | `#E7E8FD` |
| `--color-attention` | czekające pytanie, działanie nieodwracalne | `#FFA994` | `#A8321A` |
| `--color-attention-soft` | tło ostrzeżenia | `#47242C` | `#FBE9E4` |
| `--color-star` | gwiazdy i pył | `#D9D0FF` | brak gwiazd |

Koralowy `--color-attention` jest zarezerwowany. Nie służy do ozdoby.

## 3. Pozostałe skale

Makieta ma kilka wartości pośrednich, np. pismo 13, 15, 17 i 22 px. W kodzie zastępuje je najbliższa wartość z tabeli.

| Grupa | Tokeny |
|---|---|
| Krój | `--font-ui`: Instrument Sans, zapasowo Segoe UI. Plik kroju jest częścią programu, bez pobierania z internetu |
| Pismo | `--text-sm` 14 px, `--text-md` 16 px, `--text-lg` 18 px, `--text-xl` 24 px |
| Grubość | `--weight-regular` 400, `--weight-strong` 600 |
| Odstępy | `--space-1` 4, `--space-2` 8, `--space-3` 12, `--space-4` 16, `--space-5` 20, `--space-6` 24, `--space-7` 32 px |
| Zaokrąglenia | `--radius-sm` 8 px przycisk, `--radius-md` 12 px karta i pole, `--radius-lg` 16 px kafelek, `--radius-bar` 20 px szybki pasek |
| Wielkość celu | `--size-control` 44 px, najmniejsza wysokość i szerokość elementu do kliknięcia |
| Ruch | `--motion-fast` 150 ms reakcja przycisku, `--motion-pulse` 1,8 s pytanie, `--motion-drift` 26 s płynące gwiazdy |
| Warstwy | `--layer-stars`, `--layer-tiles`, `--layer-popup`, `--layer-toast`, w tej kolejności od spodu |
| Zanikanie | `--fade-top` 58 px, górna krawędź czatu |

Gdy Windows ma wyłączone animacje, tokeny ruchu mają wartość `0`.

## 4. Wspólne elementy

| Element | Zasada |
|---|---|
| Przycisk zwykły | `--color-surface`, obramowanie, `--radius-sm`, `--size-control` |
| Przycisk główny | `--color-accent`; najwyżej jeden w karcie |
| Kafelek | `--color-tile`, obramowanie, `--radius-lg` |
| Karta z pytaniem | pełne tło `--color-surface`; przyciski zawsze w kolejności: wykonaj, zawsze, nie |
| Wiersz listy | tytuł, pod nim opis `--color-text-muted`, przycisk po prawej, linia między wierszami |
| Wiadomość | użytkownik po prawej w dymku `--color-accent-soft`, V po lewej ze znakiem i bez dymku |
| Pole pisania | pełne tło, `--radius-lg`, przycisk wysyłania po prawej |
| Powiadomienie | pełne tło, treść i przyciski jak w karcie z pytaniem |

Szybki pasek i gwiezdny pył opisuje [interfejs](interfejs.md). Ich ostateczny wygląd powstanie przy budowie.

## 5. Dostępność

- Tekst ma kontrast co najmniej 4,5 : 1 z tłem, w obu wyglądach.
- Zaznaczenie klawiaturą jest zawsze widoczne.
- Kolor nie jest jedyną informacją. Towarzyszy mu słowo albo kształt.

## 6. Sprawdzanie

**Propozycja:** automatyczny test przy każdym pull requeście odrzuca kolor, rozmiar i czas wpisane poza `tokens.css` oraz tokeny, których brakuje w jednym z wyglądów. Dzięki temu konwencji pilnuje kod, a nie pamięć.
