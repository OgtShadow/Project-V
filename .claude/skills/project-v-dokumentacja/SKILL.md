---
name: project-v-dokumentacja
description: Dokumentowanie ustaleń w Project-V (lokalny asystent AI). Użyj po każdej decyzji, zmianie koncepcji, architektury lub funkcji oraz przed rozpoczęciem nowego etapu prac.
---

# Dokumentacja Project-V

Cel: dokumentacja zawsze odpowiada temu, co ustalono z użytkownikiem i co naprawdę działa.

## Zakres

Tylko projekt Project-V (repozytorium OgtShadow/Project-V). Nie korzystaj z dokumentacji, repozytoriów ani narzędzi innych projektów użytkownika.

## Gdzie co zapisać

Dokumentacja leży w `docs/` w repozytorium, po polsku, w Markdownie. Jeśli istnieje już inny układ, trzymaj się go.

| Plik | Treść |
|---|---|
| `docs/koncepcja.md` | cel, użytkownik, scenariusze, zakres i to, co jest poza nim |
| `docs/architektura.md` | komponenty, granice, przepływy, uprawnienia, diagramy |
| `docs/umiejetnosci/<nazwa>.md` | jedna umiejętność asystenta: narzędzia, parametry, uprawnienia, błędy |
| `docs/plan.md` | etapy, ich stan i kryteria ukończenia |
| `docs/decyzje/NNNN-tytul.md` | jedna decyzja na plik |
| `docs/pytania.md` | otwarte pytania i pomysły do omówienia |

`README.md` zawiera tylko krótki opis, uruchomienie i linki do `docs/`.

## Przebieg pracy

1. Przeczytaj pliki, których dotyczy zmiana, zanim coś dopiszesz.
2. Wypisz nowe ustalenia z rozmowy i podziel je na trzy grupy:
   - **Ustalone**: użytkownik to powiedział lub potwierdził.
   - **Propozycja**: pomysł Claude, którego użytkownik jeszcze nie przyjął.
   - **Otwarte**: pytanie bez odpowiedzi.
3. Ustalone wpisz do właściwego pliku. Propozycje i pytania wpisz do `docs/pytania.md` albo oznacz w tekście słowem **Propozycja**. Nigdy nie zapisuj propozycji jako decyzji. Brak odpowiedzi nie jest zgodą.
4. Istotną decyzję zapisz w osobnym pliku w `docs/decyzje/`. Gdy decyzja się zmienia, dodaj nowy plik, a w starym wpisz, co go zastąpiło.
5. Popraw wszystkie miejsca, które po zmianie są nieaktualne, także diagramy i plan.
6. Dokumentację zmieniaj w tym samym pull requeście co kod, którego dotyczy. Nie zapisuj bezpośrednio na `main`.
7. Na końcu podaj użytkownikowi w kilku zdaniach, co zapisano i co czeka na jego decyzję.

## Szablon decyzji

```markdown
# NNNN. Tytuł decyzji

- Data: RRRR-MM-DD
- Stan: przyjęta | zastąpiona przez NNNN

## Kontekst
Jaki problem rozwiązujemy.

## Decyzja
Co wybrano.

## Rozważane opcje
Co odrzucono i dlaczego.

## Skutki
Co zyskujemy, co tracimy, co trzeba zrobić.
```

## Diagramy

- Używaj PlantUML w blokach kodu `plantuml`.
- Przepływy pokazuj diagramem sekwencji lub aktywności, a podział systemu diagramem komponentów.
- Jeden diagram odpowiada na jedno pytanie. Nazwy są takie same jak w tekście i kodzie.

## Rozwijanie koncepcji

Przy większym ustaleniu zaproponuj od jednego do trzech rozszerzeń. Przy każdym podaj korzyść, koszt i etap, do którego pasuje. Wskaż też ryzyka i sprzeczności z wcześniejszymi decyzjami.

## Styl

- Konkretnie i krótko, pełnymi zdaniami.
- Oddzielaj to, co działa, od tego, co jest planowane.
- Nie wpisuj haseł, tokenów ani prywatnych danych użytkownika, bo repozytorium jest publiczne.

## Sprawdzenie na koniec

- Czy każda decyzja ma potwierdzenie użytkownika?
- Czy tekst, diagramy, plan i kod mówią to samo?
- Czy linki działają, a nowe pliki są podlinkowane?
