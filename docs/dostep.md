# Dostęp do V z innych urządzeń

**Stan:** pomysł do omówienia, 2027-01-02. Cały plik to **Propozycja**, nic nie jest postanowione. Dotyczy laptopa i telefonu. To temat na później, po etapie 6.

## Co już mamy

Interfejs to strony, a cała rozmowa idzie przez API rdzenia. Inne urządzenie mogłoby więc dostać te same strony. Brakuje trzech rzeczy:

1. **Drogi.** Rdzeń jest dostępny tylko pod `127.0.0.1`, więc nic spoza komputera go nie widzi.
2. **Szyfrowania.** Przeglądarka [traktuje zwykły adres w sieci domowej jako niezabezpieczony](https://developer.mozilla.org/docs/Web/Security/Secure_Contexts) i blokuje część funkcji, m.in. te potrzebne do powiadomień. Mikrofon też wymaga HTTPS.
3. **Logowania urządzeń.** Dziś jest jeden wspólny token.

Komputer musi być włączony. Uśpiony V nie odpowie na żadnym z tych sposobów.

## Porównanie

| Sposób | Zalety | Wady |
|---|---|---|
| **A. Prywatna sieć między własnymi urządzeniami**, np. Tailscale | działa w domu i poza nim; nie otwiera portu w routerze; gotowe HTTPS; V dalej słucha tylko na `127.0.0.1` | konto u zewnętrznej firmy, która zna listę urządzeń; program na każdym urządzeniu; nazwa komputera [trafia do publicznego rejestru certyfikatów](https://tailscale.com/docs/how-to/set-up-https-certificates.md) |
| **B. Tylko sieć domowa**, V otwiera port i ma własny certyfikat | żadnej firmy pośrodku; najszybsze | działa tylko w domu; certyfikat trzeba ręcznie dodać na każdym urządzeniu; port widzą wszyscy w tej sieci, także goście |
| **C. Własny WireGuard** | wszystko pod własną kontrolą, działa poza domem | port w routerze i publiczny adres; konfiguracja i aktualizacje po stronie użytkownika |
| **D. Publiczny adres przez tunel** | nic do instalowania na telefonie, działa z każdej przeglądarki | V, który steruje komputerem, stoi w internecie i broni go tylko logowanie |
| **E. Komunikator jako pilot**, np. bot na Discordzie | najmniej pracy, od razu na telefonie | rozmowy przechodzą przez cudzy serwer; brak kafelków i podglądu |

## Rekomendacja

**Sposób A.** Jako jedyny działa poza domem bez otwierania czegokolwiek na świat. [Tailscale Serve](https://tailscale.com/docs/features/tailscale-serve) przekazuje ruch z prywatnej sieci na lokalny port, więc rdzeń nie wymaga zmian w sieci. [Plan osobisty](https://tailscale.com/pricing?plan=personal) jest bezpłatny, tylko do użytku niekomercyjnego. Komputer trzeba wcześniej nazwać neutralnie.

B zostaje jako plan awaryjny, jeśli użytkownik nie chce konta u zewnętrznej firmy. D i E odradzam: pierwszy za dużo ryzykuje, drugi wynosi rozmowy na zewnątrz ([0006](decyzje/0006-dane-i-polaczenia.md)).

Podgląd: [dostep.svg](diagramy/dostep.svg)

```plantuml
@startuml dostep
!pragma layout smetana
skinparam componentStyle rectangle
skinparam shadowing false
title Dostęp z innych urządzeń, sposób A
node "Telefon" as T {
  [Strona V albo launcher] as P
}
node "Laptop" as L {
  [Przeglądarka lub okno V] as LB
  [Węzeł V\n(później)] as LN
}
node "Komputer z V" as C {
  [Tailscale Serve] as TS
  [Rdzeń\n127.0.0.1:5780] as R
}
P --> TS : HTTPS,\nprywatna sieć
LB --> TS : HTTPS
LN ..> TS : moduły laptopa
TS --> R : klucz urządzenia
@enduml
```

## Co trzeba dobudować

- **Parowanie.** Okno V pokazuje kod QR, telefon go skanuje i dostaje własny klucz. Zgubione urządzenie odcina się jednym przyciskiem w Ustawieniach.
- **Uprawnienia urządzenia.** Na start telefon rozmawia, czyta i uruchamia rutyny. Zgody na działania nieodwracalne z telefonu to osobny przełącznik.
- **Dziennik** zapisuje, z którego urządzenia przyszło polecenie.
- **Widok na mały ekran:** jeden kafelek naraz zamiast dwóch kolumn.

## Kolejność

1. Telefon i laptop jako ekran V: czat, zgody, rutyny i przypomnienia.
2. Własny launcher użytkownika łączy się z tym samym API, np. pole V na ekranie głównym i przyciski rutyn.
3. Moduły na laptopie: „otwórz Spotify na laptopie”. Węzeł jest na to gotowy w założeniach, ale rdzeń musi rozróżniać, na którym komputerze ma działać.

Ta sama droga przyda się, gdy Home Assistant przeniesie się na inne urządzenie: V musi się z nim połączyć, a dziś jego port widać tylko na tym komputerze.

## Do ustalenia

- Czy konto u zewnętrznej firmy, takiej jak Tailscale, jest do przyjęcia?
- Czy V ma być dostępny poza domem, czy wystarczy dom?
- Na jakim systemie działa launcher i czy da się do niego dodać połączenie z API?
