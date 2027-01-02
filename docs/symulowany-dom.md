# Symulowany dom

**Stan:** plan przyjęty 2027-01-02 ([0038](decyzje/0038-plan-symulowanego-domu.md)). Na prośbę użytkownika dom powstał wcześniej, na gałęzi `core/simulated-home`. Działa na docelowym komputerze w Docker Desktop. V jeszcze nim nie steruje: moduł `home` powstanie w swojej kolejności.

Ten plik opisuje dom: pokoje, urządzenia i sposób ich symulowania. To, co V potrafi z nim zrobić, opisuje [moduł `home`](umiejetnosci/home.md).

## Zasada

Home Assistant działa naprawdę, a zmyślone są tylko urządzenia. Działa w osobnym kontenerze na tym samym komputerze co V i da się go przenieść na inne urządzenie: V zna tylko adres i token. Na razie istnieje tylko symulowany dom, a podłączania prawdziwych urządzeń nie planujemy ([0043](decyzje/0043-dom-przenosny-kontener.md)).

Podgląd: [dom.svg](diagramy/dom.svg)

```plantuml
@startuml dom
!pragma layout smetana
skinparam componentStyle rectangle
skinparam shadowing false
title Symulowany dom: co z czym rozmawia
actor "Użytkownik" as U
package "Docker na komputerze użytkownika" {
  package "Kontener rdzenia" {
    [Rdzeń: zgody, dziennik, rutyny] as CORE
    [Moduł home] as HOME
  }
  package "Kontener Home Assistant" {
    [Home Assistant] as HA
    [Wirtualne urządzenia] as VD
    [Pilot symulacji] as SIM
  }
}
[Ten sam dom\nna innym urządzeniu] as MOVED
U --> CORE : „zgaś światło w salonie”
CORE --> HOME : MCP / stdio
HOME --> HA : REST i WebSocket, token
HA --> VD
HOME ..> MOVED : inny adres i token,\nzadanie 5.7
U --> SIM : przeglądarka,\n127.0.0.1:8123
SIM --> VD : awarie, okna
@enduml
```

## Pokoje i urządzenia

Dom jest wymyślony: pięć pomieszczeń i 21 urządzeń. Repozytorium jest publiczne, więc nie odwzorowujemy w nim prawdziwego mieszkania. Każde urządzenie jest tu po to, żeby sprawdzić coś innego.

| Pokój | Urządzenie | Co potrafi | Co sprawdza |
|---|---|---|---|
| Salon | światło główne | włącz, jasność | najprostsze polecenie |
| Salon | taśma LED przy biurku | włącz, jasność, kolor | kolory, tryb gry |
| Salon | lampka na biurku | włącz, jasność, ciepła lub zimna biel | tryb pracy |
| Salon | roleta | położenie 0–100% | ruch, który trwa |
| Salon | ogrzewanie | temperatura zadana | zmiana, której skutek widać później |
| Salon | czujnik temperatury i wilgotności | odczyt | „ile jest stopni?” |
| Salon | gniazdko telewizora | włącz | urządzenie, które nie jest światłem |
| Kuchnia | światło główne | włącz | ta sama nazwa w innym pokoju |
| Kuchnia | gniazdko ekspresu | włącz | „zrób kawę”, czyli nazwa nie wprost |
| Kuchnia | czujnik zalania | sucho lub woda | alarm |
| Sypialnia | światło główne | włącz, jasność | jak wyżej |
| Sypialnia | lampka nocna | włącz, jasność, ciepła lub zimna biel | dwa światła w pokoju: które? |
| Sypialnia | roleta | położenie 0–100% | „zasłoń wszystko” |
| Sypialnia | ogrzewanie | temperatura zadana | inna temperatura niż w salonie |
| Sypialnia | czujnik temperatury i wilgotności | odczyt | porównanie pokojów |
| Sypialnia | czujnik okna | otwarte lub zamknięte | „czy wszystko zamknięte?” |
| Łazienka | światło | włącz | jak wyżej |
| Łazienka | czujnik wilgotności | odczyt | pokój bez ogrzewania i rolety |
| Przedpokój | światło | włącz | rutyna „wychodzę” |
| Przedpokój | zamek drzwi | zamknięty lub otwarty | działanie, o które V pyta |
| Przedpokój | czujnik drzwi | otwarte lub zamknięte | zamek przy otwartych drzwiach |

**Na później**, gdy podstawa działa: robot sprzątający, czujnik ruchu, pomiar prądu. Kamer i alarmu nie planujemy.

## Jak to się zachowuje

Symulacja ma być na tyle prawdziwa, żeby wyłapać błędy V, a nie żeby udawać fizykę.

- **Roleta** jedzie około 15 sekund. V nie może więc powiedzieć „zasłonięte”, dopóki się porusza.
- **Temperatura** w pokoju zbliża się do zadanej o 0,1 stopnia na minutę. Po „ustaw 22” pokój nie ma od razu 22.
- **Stan przetrwa restart**, tak jak w prawdziwym domu.
- **Pilot symulacji** to osobna strona w Home Assistant. Użytkownik ustawia na niej to, czego V nie może zmienić: otwarte okno, wodę w kuchni, wilgotność. Są też dwa przełączniki awarii dla lampki nocnej: „nie odpowiada” i „przyjmuje polecenie, ale nic nie robi”.

Symulacja nie pokaże zasięgu, rozładowanych baterii ani dziwactw konkretnych producentów. Przy samej symulacji to nie przeszkadza.

## Jak to zbudować

| Sposób | Za | Przeciw |
|---|---|---|
| **Urządzenia z szablonów Home Assistant** (wybór) | [wbudowane](https://www.home-assistant.io/integrations/template/): światła, rolety, ogrzewanie, przełączniki, zamki i czujniki, bez dodatków. Cały dom to pliki tekstowe w repozytorium. Dowolne zachowanie, także awarie | trzeba je opisać samemu |
| [Zestaw pokazowy `demo`](https://www.home-assistant.io/integrations/demo/) | jedna linijka | cudze pokoje i nazwy, dziesiątki zbędnych urządzeń |
| Dodatek [hass-virtual](https://github.com/twrecked/hass-virtual) | gotowe urządzenia, pamięta stan | cudzy kod do pilnowania, a nowa wersja jest dopiero w becie |
| Własny symulator przez MQTT | najbliżej prawdziwych urządzeń Zigbee | dodatkowy program i serwer MQTT |

Stan każdego urządzenia trzymają pomocnicze [przełączniki](https://www.home-assistant.io/integrations/input_boolean/) i [liczby](https://www.home-assistant.io/integrations/input_number) Home Assistant, bo one wracają po restarcie.

## Uruchamianie

Potrzebny jest Docker Desktop. Za pierwszym razem pobiera się około 700 MB, a na dysku zajmuje to niecałe 4 GB.

| Polecenie | Co robi |
|---|---|
| `scripts/home.ps1` | stawia i uruchamia dom, a na końcu podaje adres strony, login i hasło |
| `scripts/home.ps1 -Reset` | przywraca stan początkowy urządzeń. To samo robi przycisk na stronie pilota |
| `scripts/home.ps1 -Check` | sprawdza wszystkie urządzenia i awarie, około pół minuty, i przywraca stan początkowy |
| `scripts/home.ps1 -Stop` | zatrzymuje dom, stan urządzeń zostaje |
| `scripts/home.ps1 -New` | usuwa dom razem z kontami i historią, i stawia go od nowa |

- Strona jest pod adresem `http://127.0.0.1:8123/simulated-home`, tylko na tym komputerze. Pierwsza zakładka to dom, druga to pilot symulacji.
- Dom działa osobno od V: to usługa `homeassistant` w `docker-compose.yml`, włączana profilem `home`. Uruchomiony wstaje razem z Dockerem, dopóki nie zatrzyma go `-Stop`.
- Opis urządzeń leży w `simulated-home/`, po jednym pliku na pokój. Po zmianie wystarczy ponownie uruchomić `scripts/home.ps1`.
- Konta, tokeny i historia są w wolumenie Dockera, poza repozytorium. Hasło jest losowe.
- Wersja Home Assistant jest przypięta, nie starsza niż 2026.12.2, bo wcześniejsze mają [poważną lukę](https://www.home-assistant.io/blog/2026/12/11/critical-security-update-in-home-assistant-2026-12-2/).

## Co już wiadomo

Sprawdzone 2027-01-02 w Dockerze na Linuksie i w Docker Desktop 4.88.1 na docelowym komputerze:

- Pierwsze uruchomienie z pobraniem obrazu i sprawdzeniem trwało 2 min 15 s, a ponowny start 5 s. Wszystkie urządzenia i obie awarie przechodzą `-Check`.
- Konto V nie ma uprawnień administratora, a mimo to odczytuje pokoje i etykiety oraz steruje urządzeniami. Lista urządzeń w osobnym pliku nie będzie więc potrzebna.
- Inny kontener w tej samej sieci steruje domem pod adresem `http://homeassistant:8123`. Tak samo połączy się rdzeń.
- Stan przetrwał restart, a roleta zatrzymana w połowie drogi dokończyła ruch (sprawdzone na Linuksie).
- Kontener zajmuje 336 MB pamięci RAM, zmierzone krótko po starcie.
- Pokoje i konta zakłada skrypt przez API, którego część nie jest opisana w dokumentacji. Przy zmianie wersji trzeba uruchomić `-New -Check`.

## Na co uważać

- **Docker Desktop.** Home Assistant [pisze, że Docker Desktop nie zadziała](https://www.home-assistant.io/installation/generic-x86-64-other/). Symulacja działa mimo to, bo nie szuka urządzeń w sieci i wystarcza jej zwykły port.
- **Wyłączony komputer** wyłącza też dom i jego automatyzacje, dopóki dom działa na tym samym komputerze.

## Przenoszenie

Sprawdzi to zadanie 5.7, więc poniższe kroki są jeszcze niewypróbowane:

- Opis urządzeń jest w repozytorium, a konta, pokoje i stan w wolumenie `projectv_home_data`. Przeniesienie to kopia jednego i drugiego.
- V dostaje nowy adres i token. Kod modułu się nie zmienia.
- Port jest dziś dostępny tylko na tym komputerze. Na innym urządzeniu trzeba go udostępnić w sieci domowej.

## Zadania

Zadania 5.1–5.7, kryteria i kolejność są w [planie](plan.md#etap-5-dom).
