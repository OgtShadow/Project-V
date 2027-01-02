# Koncepcja Project V

**Oznaczenia:** „Ustalone” oznacza wyraźną zgodę autora projektu, „Propozycja” to pomysł Claude'a, który na nią czeka.

Zobacz też: [architektura](architektura.md), [interfejs](interfejs.md), [styl](styl.md), [plan](plan.md), [pytania i propozycje](pytania.md), [rejestr decyzji](decyzje/README.md).

## 1. Wizja

**Ustalone.** V to osobisty asystent AI działający lokalnie na komputerze użytkownika. Wykonuje proste zadania, pomaga zarządzać komputerem, a w przyszłości także domem.

Zasady całego systemu:

1. **Podstawą jest prosty system modułów.** Ustalone. Każda umiejętność to niezależny moduł. Moduły najwyżej udostępniają sobie narzędzia, a nowy moduł dodaje się bez zmian w rdzeniu.
2. **Lokalnie i cicho.** Ustalone. Model działa na komputerze, a dane nie wychodzą na zewnątrz bez powodu. Z sieci korzysta tylko zadanie, które jej potrzebuje, i nie wymaga to pytania za każdym razem. Połączeń przychodzących nie tworzymy bez potrzeby.
3. **Model wybiera narzędzia, które mu udostępniono.** Ustalone. V pyta przed działaniem nieodwracalnym, a użytkownik może dać zadaniu stałą zgodę. Pilnuje tego kod, a nie model.
4. **Wszystko trafia do dziennika.** Ustalone. Działania, które da się cofnąć, mają dodatkowo osobny dziennik cofania.
5. **Podstawy działają bez modelu.** Ustalone. Gdy karta jest zajęta albo model nie odpowiada, podstawowe polecenia i przypomnienia nadal działają.
6. **Łatwe wdrożenie na innym urządzeniu.** Ustalone. Co się da, działa w Dockerze. Poza nim zostaje tylko to, co wymaga pulpitu Windows.

## 2. Jak to ma wyglądać w praktyce

Kierunek scenariuszy jest ustalony, szczegóły dopracujemy przy planowaniu modułów.

**Porządki.** „Posprzątaj pobrane.” V odpowiada: „Mam 84 pliki. Proponuję 31 dokumentów do Dokumentów, 40 zdjęć do Obrazów i 13 instalatorów do Kosza. Wykonać?” Po zgodzie przenosi pliki. „Cofnij” przywraca poprzedni stan.

**Tryb pracy (na przyszłość).** „Zaczynamy pracę.” V otwiera wszystko, co jest potrzebne do pracy, włącza światło i zamyka niepotrzebne programy.

**Tryb gry (na przyszłość).** „Czas na granie.” V uruchamia grę i Discorda, włącza muzykę i łączy z kanałem głosowym.

Oba tryby łączą narzędzia kilku modułów, a żaden moduł nie wie o pozostałych. **Propozycja:** za pierwszym razem model układa kroki z dostępnych narzędzi i pokazuje jedną listę do zatwierdzenia. Zatwierdzony tryb zapisuje się jako rutyna ze stałą zgodą, więc później działa od razu i bez modelu. Model wraca do gry przy odstępstwach, np. „zaczynamy pracę, ale bez muzyki”.

**Przypomnienie.** „Przypomnij mi jutro o 18, żeby zadzwonić do mechanika.” Jeśli komputer był o tej porze wyłączony, V przypomina po włączeniu i mówi, że się spóźnił.

**Podpowiedź.** „Na dysku zostało 12 GB, a 30 GB zajmują stare instalatory. Pokazać listę?” V sam proponuje, ale sam nie usuwa.

**Gra.** „Zwolnij kartę.” V usuwa model z pamięci GPU. Proste polecenia dalej działają.

**Dom.** „Wychodzę.” V gasi światła przez Home Assistant i pyta, czy uśpić komputer.

## 3. Umiejętności

**Ustalone:** na liście do zrobienia są wszystkie poniższe umiejętności. Telefon czeka na później ([0044](decyzje/0044-pomysly-do-etapow-3-6.md)). Kolejność opisuje [plan](plan.md).

| Umiejętność | Przykłady |
|---|---|
| Programy | otwórz, przełącz, zamknij |
| System | miejsce na dysku, co spowalnia komputer, uśpij |
| Pliki | znajdź, uporządkuj, cofnij |
| Przypomnienia | jednorazowe i cykliczne |
| Muzyka i dźwięk | pauza, następny utwór, głośność |
| Pamięć | „zapamiętaj”, „co o mnie wiesz”, „zapomnij” |
| Rutyny i tryby | „zaczynamy pracę”, „czas na granie” |
| Discord | połącz z kanałem głosowym, wycisz, udostępnij okno gry; bez wiadomości |
| Głos | mowa po polsku w obie strony |
| Dom | światła, ogrzewanie, sceny |
| Projekty | „otwórz projekt X”, co zostało niedokończone |
| Kalendarz | „co mam dziś?”, „dodaj spotkanie jutro o 15” |
| Notatki | „zanotuj…”, „pokaż notatki o…” |
| Zaznaczony tekst | „przetłumacz to”, „co to za błąd?” |
| Moje dokumenty | „znajdź umowę z operatorem i powiedz, do kiedy trwa” |
| Ekran | „co oznacza ten błąd?” na podstawie zrzutu na żądanie |

Umiejętność to coś, co V potrafi z punktu widzenia użytkownika. Moduł to jej techniczna realizacja. Pamięć, rutyny i głos wymagają też części w rdzeniu lub kliencie.

## 4. Czego na razie nie robimy (Propozycja)

- Kubernetesa, brokera komunikatów i osobnych baz dla każdej umiejętności. To jeden komputer i jeden użytkownik.
- Dowolnych poleceń PowerShella wymyślanych przez model. Każda możliwość jest konkretnym narzędziem.
- Klikania po ekranie za użytkownika. Zawodne i trudne do zabezpieczenia.
- Obsługi wielu użytkowników.
- Własnego systemu smart home. Od tego jest Home Assistant.
- Połączenia z telefonem. Ustalone: na później.
