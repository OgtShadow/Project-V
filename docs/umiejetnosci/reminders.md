# Moduł reminders

**Stan:** zbudowany w zadaniu 2.11 na gałęzi `modul/reminders`. Kod: `modules/reminders/`.

## Zakres

Przypomnienia o wybranej porze, jednorazowe i powtarzane. Gdy przychodzi pora, V sam się odzywa. Najbliższe przypomnienia widać w oknie, w „Dzisiaj”, jako „Nadchodzi”.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `reminders_list` | brak | 0 | nie dotyczy |
| `reminders_add` | `text`, a do tego `in_minutes` albo `date` i `time`; `repeat` | 1 | usuwa dodane przypomnienie |
| `reminders_change` | `id` i to, co ma się zmienić | 1 | przywraca poprzednią treść i termin |
| `reminders_delete` | `id` | 1 | przywraca usunięte przypomnienie |
| `reminders_restore` | dane z dziennika cofania | 1 | używa go tylko „cofnij” |

**Termin.** Model nie zna bieżącej daty, więc podaje ją słowami, a dzień liczy moduł:

- `in_minutes`: „za 20 minut”, „za dwie godziny”, najwyżej rok;
- `date`: `today`, `tomorrow`, dzień tygodnia, `2027-02-28` albo `02-28` (najbliższy taki dzień);
- `time`: godzina, np. `18:00`. Sama godzina oznacza najbliższą taką, więc „o 8” wieczorem to jutro rano. Sam dzień oznacza 9:00.

**Powtarzanie** (`repeat`): `never`, `daily`, `weekdays` (od poniedziałku do piątku), `weekly`, `monthly`, `yearly`. Przypomnienie na 31. dzień miesiąca w krótszym miesiącu przychodzi ostatniego dnia, a potem wraca na 31.

## Kiedy przychodzi pora

- Moduł wysyła powiadomienie, a rdzeń przechowuje je, dopóki użytkownik go nie zamknie. Nie ginie więc, gdy program z paskiem nie działa.
- Przyciski: „Zrobione” zamyka, „Za godzinę” dodaje takie samo przypomnienie na później.
- **Spóźnione:** jeśli V w tym czasie nie działał, przypomnienie przychodzi zaraz po starcie i podaje, kiedy miało być. Powtarzane przychodzi wtedy tylko raz, a nie osobno za każdy opuszczony termin.

## Uprawnienia

Miejsce działania: rdzeń (`core`). Sieć: brak. Foldery: tylko własny folder danych modułu w wolumenie rdzenia. Strefę czasową kontenera ustawia `PROJECTV_TIMEZONE` w `.env`, domyślnie `Europe/Warsaw`.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Brak terminu | V pyta, kiedy przypomnieć |
| Termin już minął | V mówi, że ta pora minęła, i podaje bieżącą datę |
| Nie ma przypomnienia o tym numerze | V sprawdza listę |
| „Cofnij”, gdy przypomnienie w międzyczasie zmieniono albo już przyszło | nic się nie zmienia, a V mówi dlaczego |

## Testy

- **Testy modułu** (`modules/reminders/tests/`): liczenie terminów, restart, spóźnienie, powtarzanie, koniec miesiąca, cofanie.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/reminders/`): dodanie, zmiana, usunięcie i cofnięcie każdego z nich.
- **Zestaw poleceń:** dziewięć poleceń po polsku.
