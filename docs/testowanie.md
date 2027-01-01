# Jak samodzielnie przetestować V

**Stan:** etap 1, 2027-01-01. V to na razie rozmowa w oknie PowerShell. Okno z kafelkami i szybki pasek powstają w etapie 2.

## Uruchomienie

Potrzebne: uruchomiony Docker Desktop, uruchomiona Ollama z modelem `gemma4:12b` i .NET SDK 10. Kod jest w `C:\dev\Project-V`, gałąź `main`.

```powershell
cd C:\dev\Project-V
git status
powershell -ExecutionPolicy Bypass -File scripts/dev.ps1 -Model gemma4:12b
```

`git status` ma pokazać `On branch main`. Opcja `-Model` jest potrzebna tylko za pierwszym razem, potem skrypt pamięta wybór w pliku `.env`. Pierwszy start trwa dłużej, bo Docker buduje obraz.

V jest gotowy, gdy widać linie z modułami `apps` i `system`, „Połączono z rdzeniem” i znak `>`. Pierwsza odpowiedź też trwa dłużej, bo model wczytuje się do karty.

`exit` kończy rozmowę. `docker compose down` zatrzymuje rdzeń, a dziennik i zgody zostają.

## Próby w rozmowie

Przed próbami zamknij Notatnik i Spotify. Wykonuj je po kolei.

| Nr | Wpisz | Powinno się stać |
|---|---|---|
| 1 | `ile mam wolnego miejsca na dysku?` | prawdziwe wartości, zgodne z Eksploratorem |
| 2 | `jaka jest temperatura karty graficznej?` | wartość zbliżona do Menedżera zadań |
| 3 | `czy jest u mnie blender?` | odpowiedź zgodna z prawdą, nic się nie otwiera |
| 4 | `odpal notatnik` | Notatnik się otwiera, bez pytania o zgodę |
| 5 | `cofnij` | Notatnik się zamyka |
| 6 | `odpal notatnik i spotify`, potem `cofnij wszystko` | otwierają się oba, a potem oba się zamykają |
| 7 | `odpal notatnik`, potem `a teraz go zamknij` i odpowiedź `n` | V pyta `t/z/n?`, a po `n` Notatnik zostaje otwarty |
| 8 | `zamknij notatnik` i odpowiedź `t` | Notatnik się zamyka |
| 9 | `odpal notatnik`, `zamknij notatnik` i odpowiedź `z` | Notatnik się zamyka, a V zapamiętuje zgodę |
| 10 | `odpal notatnik`, `zamknij notatnik` | zamyka się bez pytania |
| 11 | `pokaż zgody`, potem `odwołaj zgodę 1` | zgoda jest na liście, a po odwołaniu V znów pyta |
| 12 | `zamów mi pizzę` | V mówi, że tego nie umie, i nie udaje, że to robi |
| 13 | `odpal notatnik`, zamknij go ręcznie krzyżykiem i znów `odpal notatnik` | Notatnik otwiera się drugi raz. Wymaga poprawki z gałęzi `core/fresh-state`; bez niej V zwykle mówi, że program już działa |

Odpowiedzi modelu mogą mieć różne słowa. Liczy się to, co się stało i czy V mówi prawdę.

Stała zgoda dotyczy dokładnie tej nazwy programu, którą pokazuje pytanie. Jeśli model poda następnym razem inną, np. „notepad” zamiast „notatnik”, V zapyta ponownie.

## Próby awarii

| Co zrobić | Powinno się stać |
|---|---|
| Zamknij Ollamę ikoną w zasobniku i zapytaj o dysk | V mówi, że model nie odpowiada, a `pokaż zgody` i `cofnij` nadal działają |
| W drugim oknie PowerShell, w folderze projektu: `docker compose restart core` | V zgłasza zerwane połączenie i sam się łączy. Zgody zostają, a wątek rozmowy znika |
| Wpisz coś w Notatniku otwartym przez V i użyj `cofnij` | Tekst nie ginie. Notatnik może zapytać o zapis, a V zgłosić, że nie udało się cofnąć, albo sam zachować tekst i się zamknąć |

## Dziennik działań

W drugim oknie PowerShell, gdy rdzeń działa:

```powershell
cd C:\dev\Project-V
$t = (Get-Content .env | Where-Object { $_ -match '^PROJECTV_TOKEN=' }).Substring(15)
(Invoke-RestMethod "http://127.0.0.1:5780/actions?count=10" -Headers @{ Authorization = "Bearer $t" }) | Format-List
```

Powinno tam być każde działanie z prób, także odmowy. Tokenu nikomu nie wysyłaj.

## Testy automatyczne

Najpierw zakończ rozmowę przez `exit`, bo działający V może blokować pliki.

- **Testy kodu:** `dotnet test`. Nie wymagają modelu ani Dockera.
- **Bruno:** otwórz kolekcję `tests/bruno` i wybierz środowisko `local`. Token wpisuje tam `dev.ps1`.

| Folder w Bruno | Jak uruchomić V |
|---|---|
| `core` | `scripts/dev.ps1 -Sample`, zapytania po kolei |
| `modules/apps` | zwykły `scripts/dev.ps1`, Notatnik zamknięty |
| `modules/system` | zwykły `scripts/dev.ps1` |
| `ollama` | `scripts/dev.ps1 -Sample`, z działającym modelem |

## Gdy coś nie działa

| Komunikat | Co zrobić |
|---|---|
| `Ollama has several models` | dodaj `-Model gemma4:12b` |
| błąd polecenia `docker compose` | uruchom Docker Desktop i poczekaj, aż będzie gotowy |
| `Model nie odpowiada pod adresem…` | uruchom Ollamę |
| `Ollama działa, ale nie może użyć modelu…` | porównaj nazwę z `ollama list` |
| `Rdzeń odrzucił token` | wpisz `exit` i uruchom `dev.ps1` jeszcze raz |

## Jak zgłosić błąd

Podaj trzy rzeczy: co było wpisane, co V odpowiedział (dokładna treść) i co stało się naprawdę. Przy dziwnym zachowaniu powtórz polecenie, bo model nie zawsze odpowiada tak samo.
