# Moduł memory

**Stan:** zbudowany w zadaniu 3.2 na gałęzi `modul/memory`. Kod: `modules/memory/`. Pierwsza próba z prawdziwym modelem: zapamiętywanie, poprawianie i zapominanie działa, a cały zestaw poleceń przeszedł 252 z 264 prób. Po poprawieniu opisów narzędzi polecenia o pamięci przeszły 45 z 45 prób. Z tym modułem samo „zapisz” jest niejednoznaczne: bez słów „zapamiętaj” lub „sobie” V może dopytać, co i gdzie zapisać.

## Zakres

V pamięta to, o co poprosi użytkownik: „zapamiętaj, że…”, „co o mnie wiesz”, „zapomnij o…”. Wpisy przetrwają `/nowy`, streszczenie rozmowy i restart. Widać je w Ustawieniach, w części „Pamięć”, i tam też da się je usunąć.

V może sam zaproponować zapamiętanie czegoś, ale zapisuje dopiero po potwierdzeniu ([0035](../decyzje/0035-plan-etapu-3.md)). Pilnuje tego opis narzędzia, czyli model, a nie kod. Każdy zapis widać jednak w „Ostatnio zrobione” i można go cofnąć.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `memory_list` | brak | 0 | nie dotyczy |
| `memory_find` | `query` | 0 | nie dotyczy |
| `memory_add` | `text` | 1 | usuwa dodany wpis |
| `memory_change` | `id`, `text` | 1 | przywraca poprzednią treść |
| `memory_delete` | `id` | 1 | przywraca usunięty wpis |
| `memory_restore` | dane z dziennika cofania | 1 | używa go tylko „cofnij” |

## Co V ma zawsze pod ręką

Rdzeń dokleja wpisy do każdego zapytania do modelu (pole `facts` w `module.json`). Model czyta je za każdym razem, więc jest limit:

- wpis do 200 znaków, a wszystkie razem do 2000 znaków, czyli kilkadziesiąt krótkich faktów;
- pierwszeństwo mają najnowsze;
- o pozostałych model wie tylko, ile ich jest, i szuka ich przez `memory_find`. Szukanie pomija wielkość liter, polskie znaki i końcówki, więc „kawę” znajduje „kawa”.

Jeden wpis ma najwyżej 1000 znaków, a wpisów może być 1000. Ten sam fakt zapisuje się raz.

## Uprawnienia i prywatność

- Miejsce działania: rdzeń (`core`). Sieć: brak. Foldery: tylko własny folder danych modułu w wolumenie rdzenia.
- Po przeczytaniu cudzego tekstu każda zmiana w pamięci wymaga zgody, żeby ukryte polecenie nie zostało w niej na stałe.
- Wpisy są zapisane zwykłym tekstem. Hasła, PIN-y i numery kart nie powinny tu trafiać: opis narzędzia zabrania tego modelowi, ale kod tego nie sprawdza.
- „Zapomnij” usuwa wpis z pamięci, więc V już go nie używa. Treść zostaje w rozmowie i w dzienniku, bo inaczej nie dałoby się tego cofnąć.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Pusty albo za długi tekst | nic się nie zapisuje, a V mówi dlaczego |
| Nie ma wpisu o tym numerze | V sprawdza listę |
| 1000 wpisów | V prosi o usunięcie części |
| „Cofnij”, gdy wpis w międzyczasie zmieniono | nic się nie zmienia, a V mówi dlaczego |
| Moduł nie działa | rozmowa działa dalej, tylko bez zapamiętanych faktów |

## Testy

- **Testy modułu** (`modules/memory/tests/`): restart, cofanie, powtórzenia, limit, szukanie z odmianą, błędne argumenty.
- **Testy rdzenia** (`ChatTests`): fakty po `/nowy`, usuwanie z okna, zgoda po cudzym tekście, także w kolejce.
- **Bruno** (`tests/bruno/modules/memory/`): dodanie, lista, usunięcie i cofnięcie.
- **Zestaw poleceń:** dziewięć poleceń po polsku.
