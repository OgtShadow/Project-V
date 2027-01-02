# Moduł home: dom

**Stan:** plan przyjęty 2027-01-02 ([0038](../decyzje/0038-plan-symulowanego-domu.md)). Kodu jeszcze nie ma. Dom, na którym moduł powstaje i jest testowany, opisuje [symulowany dom](../symulowany-dom.md).

## Zakres

Światła, gniazdka, rolety, ogrzewanie, zamek i odczyt czujników przez Home Assistant. Moduł nie wie, czy urządzenia są prawdziwe.

V widzi tylko te urządzenia, które użytkownik oznaczył w Home Assistant etykietą „V”. Gniazdka lodówki albo routera wystarczy nie oznaczyć.

## Przykłady

| Użytkownik mówi | V robi |
|---|---|
| „zapal światło w salonie na połowę” | światło główne na 50% |
| „zgaś wszystko” | gasi wszystkie światła, gniazdek nie rusza |
| „za jasno tu” | pyta, w którym pokoju, bo sam tego nie wie |
| „ustaw 21 stopni w sypialni” | „Ustawione 21, teraz jest 19,4.” |
| „zasłoń okna” | „Rolety się zasłaniają.” |
| „czy wszystko zamknięte?” | „Zamek tak, ale okno w sypialni jest otwarte.” |
| „zrób kawę” | włącza gniazdko ekspresu i mówi, że zrobił tylko tyle. Kawy w proszku V nie dosypie |

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `home_state` | opcjonalnie `room`, `device` | 0 | nie dotyczy |
| `home_light` | `room` lub `device`, `on`, opcjonalnie `brightness`, `color` | 1 | poprzednia jasność i kolor każdego światła |
| `home_switch` | `device`, `on` | 1 | poprzedni stan |
| `home_cover` | `room` lub `device`, `position` | 1 | poprzednie położenie |
| `home_climate` | `room`, `temperature` | 1 | poprzednia temperatura zadana |
| `home_lock` | `device` | 2 | brak |
| `home_unlock` | `device` | 2 | brak |
| `home_restore` | dane z dziennika cofania | 1 | używa go tylko „cofnij” |

- **Pokój „wszędzie”** oznacza cały dom. `home_light` bez nazwy urządzenia obejmuje wszystkie światła w pokoju.
- **Zamek.** Zamknięcie też ma poziom 2, bo „cofnij” otwierałoby drzwi bez pytania. Kto zamyka często, daje stałą zgodę na zamykanie, a otwieranie nadal pyta.
- **Ogrzewanie** przyjmuje od 16 do 24 stopni. Zakres da się zmienić w ustawieniach modułu.
- **Cofanie** rusza tylko urządzenia, których nikt w międzyczasie nie zmienił. O pozostałych V mówi.
- **Bez modelu** działają gotowe zdania: „zgaś wszystkie światła”, „zapal wszystkie światła”, „zasłoń rolety”, „odsłoń rolety”, a z nazwą pokoju, gdy model nie odpowiada, „zapal światło {room}” i „zgaś światło {room}”.

## Dom w rutynach

Rutyny układa rdzeń (zadanie 3.3), a moduł daje im tylko narzędzia. Na start:

| Rutyna | Kroki w domu |
|---|---|
| „wychodzę” | gasi światła, wyłącza gniazdka ekspresu i telewizora, ustawia ogrzewanie na 17 stopni, zamyka zamek odczytuje stan (`home_state`) i mówi, które okno zostało otwarte. Na końcu pyta, czy uśpić komputer |
| „wróciłem” | światło w przedpokoju i salonie, ogrzewanie 21 |
| „film” | rolety w dół, światło główne zgaszone, taśma LED na 10% |
| tryb pracy | lampka na biurku na 80%, zimna biel |
| tryb gry | taśma LED fioletowa na 40%, światło główne zgaszone |

- **Uśpienie w „wychodzę”.** Rutyna ma jedną zgodę na całość, więc pytanie by zniknęło. Krok uśpienia potrzebuje znacznika „zawsze pytaj”, który powstanie w zadaniu 3.3.
- **Otwarte drzwi w „wychodzę”.** Zamek się wtedy nie zamyka, V mówi o tym, a pozostałe kroki wykonują się mimo to.

„Koniec pracy” zostaje bez zmian i zamyka tylko VS Code ([0037](../decyzje/0037-rutyna-koniec-pracy.md)).

## Połączenie z Home Assistant

Moduł używa zwykłego API Home Assistant: [REST](https://developers.home-assistant.io/docs/api/rest/) do poleceń i stanów, [WebSocket](https://developers.home-assistant.io/docs/api/websocket) do odczytu pokojów i etykiet.

Nie używamy [serwera MCP Home Assistant](https://www.home-assistant.io/integrations/mcp%5Fserver/):

- jego narzędzia nie mają naszych poziomów ryzyka, cofania ani polskich opisów, więc moduł i tak musiałby je opakować;
- jego dokumentacja opisuje logowanie przez OAuth, a API wystarczy token.

**Token** należy do osobnego konta Home Assistant bez uprawnień administratora. Leży razem z adresem w folderze danych modułu, poza repozytorium. Model go nie widzi.

- W symulacji adres i token zapisuje skrypt stawiający dom.
- Przy prawdziwym domu użytkownik wpisuje je w skrypcie, który pyta o nie w PowerShellu i zapisuje w danych modułu. Okna ustawień modułu jeszcze nie ma.
- Tokenu nie podaje się w czacie, bo zostałby w historii rozmowy. Gdy go brakuje, V podaje nazwę skryptu i nie prosi o wklejenie.

## Uprawnienia

Miejsce działania: `core`, w kontenerze. Foldery: tylko własny. Sieć: tylko adres Home Assistant, czyli w symulacji sąsiedni kontener. Nic nie wychodzi do internetu.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Nieznany pokój lub urządzenie | V podaje te, które zna |
| Pasuje kilka urządzeń | V pyta, o które chodzi |
| Urządzenie nie odpowiada | V nazywa je, a resztę wykonuje |
| Urządzenie przyjęło polecenie, ale stan się nie zmienił w 5 sekund | V mówi, że wysłał polecenie, ale nie widzi skutku. Nie twierdzi, że się udało |
| Temperatura spoza zakresu | nic się nie zmienia, a V podaje zakres |
| Zamek przy otwartych drzwiach | V nie zamyka i mówi dlaczego |
| Home Assistant nie działa | jasny komunikat, a inne moduły działają dalej |
| Token odrzucony | V mówi, którym skryptem ustawić nowy |

## Testy

- **Testy modułu** (`modules/home/tests/`): z atrapą API, bez Home Assistant. Odmiana nazw pokojów („w kuchni”, „sypialnię”) i urządzeń („lampa”, „lampę”), cofanie grupy świateł, każdy błąd z tabeli.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/home/`): na symulowanym domu, po przywróceniu stanu początkowego. Na GitHubie tylko wtedy, gdy Home Assistant wstaje tam rozsądnie szybko.
- **Zestaw poleceń:** około 25 zdań, w tym niejednoznaczne („zgaś światło” bez pokoju), z kilkoma krokami i takie, których V ma nie wykonać.
- **Oko użytkownika:** strona Home Assistant obok okna V. Widać na niej, czy lampa naprawdę zgasła.

## Do sprawdzenia w zadaniu 5.1

- Czy konto bez uprawnień administratora może odczytać pokoje i etykiety. Jeśli nie, listę urządzeń trzyma plik w folderze modułu.

## Zmiany w rdzeniu przed modułem

- **Pole `network`:** wpis `"setting:address"` zamiast adresu, bo adres prawdziwego domu nie może trafić do publicznego repozytorium (zadanie 5.2a).
- **Dopasowanie polskich nazw:** upraszczanie tekstu i ostrożne dopasowanie z modułu `apps` przechodzą do `ModuleSdk`, a `home` z nich korzysta (zadanie 5.2b). Luźne szukanie zostaje w `memory`, bo mogłoby trafić w złe urządzenie.

## Później

- **Alarm o wodzie.** W trakcie gry i filmu V wstrzymuje powiadomienia, więc alarm czekałby do końca meczu. Potrzebny jest osobny rodzaj powiadomienia, który przebija ciszę, a to zmiana w rdzeniu i w oknie. Trzeba to rozstrzygnąć przed prawdziwym czujnikiem.
- **„Zgaś światło za 10 minut”.** Przypomnienia niczego nie wykonują, a zadania o stałej porze uruchamiają tylko rutyny.
- **Automatyzacje,** które mają działać przy wyłączonym komputerze, należą do Home Assistant na osobnym urządzeniu.
