---
name: project-v-front
description: Zmiany frontu w Project-V (lokalny asystent AI). Użyj przed każdą zmianą wyglądu lub kodu interfejsu, także drobną, aby najpierw sprawdzić konwencję stylu i tokeny projektu.
---

# Front w Project-V

Cel: interfejs wygląda jak jedna całość, a każda wartość wyglądu pochodzi z tokenu.

Zastosuj też skill `project-v-praca`: najpierw plan, potem zmiana.

## Zanim cokolwiek zmienisz

1. Przeczytaj `docs/styl.md`. To konwencja stylu: zasady, tokeny i wspólne elementy.
2. Przeczytaj w `docs/interfejs.md` część o ekranie, którego dotyczy zmiana.
3. Otwórz plik z tokenami i sprawdź, czy zgadza się z `docs/styl.md`. Jeśli nie, powiedz o tym i nie zgaduj, która wersja jest właściwa.
4. Poszukaj w kodzie podobnego elementu. Użyj go albo rozszerz, zamiast tworzyć drugi.

Jeśli `docs/styl.md` nie istnieje na Twojej gałęzi, zatrzymaj się i zgłoś to.

## W trakcie

- Kolory, pismo, odstępy, zaokrąglenia, cienie, ruch i warstwy bierz wyłącznie z tokenów. Dozwolone wyjątki wymienia `docs/styl.md`.
- Używaj tokenu zgodnie z jego przeznaczeniem, a nie dlatego, że ma pasujący kolor.
- Brakuje tokenu? Najpierw sprawdź, czy wystarczy istniejący. Jeśli nie, dopisz nowy do `docs/styl.md` z wartością dla ciemnego i jasnego wyglądu, potem do kodu, i powiedz o nim użytkownikowi.
- Prośba użytkownika, która łamie konwencję, zmienia konwencję. Popraw token lub zasadę, aby zmiana objęła cały interfejs. Gdy ma to być jednorazowy wyjątek, zapisz w `docs/styl.md` dlaczego.

## Zanim skończysz

- W zmienionych plikach nie ma kolorów ani rozmiarów wpisanych ręcznie, poza plikiem tokenów i dozwolonymi wyjątkami.
- Zmianę obejrzano w ciemnym i jasnym wyglądzie, przy wąskim i szerokim kafelku.
- Wszystko da się obsłużyć klawiaturą, a zaznaczenie jest widoczne.
- Ruch znika, gdy Windows ma wyłączone animacje.
- `docs/styl.md` i `docs/interfejs.md` opisują to, co naprawdę powstało.

Na koniec podaj, jakich tokenów użyto, a jakie dodano lub zmieniono. Jeśli czegoś nie obejrzano, napisz to wprost.
