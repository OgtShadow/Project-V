# Głos

**Stan:** plan przyjęty 2027-01-02 ([0040](decyzje/0040-plan-etapu-4.md)). Nic jeszcze nie powstało. Liczby i wybór narzędzi potwierdzi dopiero próba z zadania 4.1.

Zadania są w [planie](plan.md#etap-4-głos-po-polsku).

## Zasada

Głos to drugi sposób pisania do V i drugi sposób czytania odpowiedzi. Rozmowa, zgody, moduły i dziennik zostają te same. Gdy głos nie działa, wszystko da się zrobić z paska.

Cała mowa działa na procesorze, bo na karcie nie ma na nią miejsca:

| Stan karty | Wolna pamięć karty | Głos | Co V rozumie |
|---|---|---|---|
| pełny | ok. 1,9 GB | procesor | wszystko |
| oszczędny | ok. 5 GB, potrzebne grze | procesor | wszystko, wolniej |
| poza kartą | ok. 11 GB, potrzebne grze | procesor | gotowe zdania, rutyny i komendy; o resztę pyta |

W stanie oszczędnym część modelu też może liczyć się na procesorze. Rozpoznawanie kończy się, zanim model zacznie, więc nie przeszkadzają sobie. Jednocześnie działają tylko model i czytanie początku odpowiedzi. Czy gra to odczuje, pokaże próba.

## Przebieg

Podgląd: [glos.svg](diagramy/glos.svg)

```plantuml
@startuml glos
!pragma layout smetana
skinparam shadowing false
title Polecenie głosem
actor "Użytkownik" as U
participant "Program głosu\n(Windows, procesor)" as G
participant "Rdzeń" as R
participant "Model" as M
participant "Moduł" as D
U -> G : „hej V, zamknij Spotify”\nalbo przytrzymany skrót
G -> G : wykrycie mowy,\nmowa na tekst
alt brak zwrotu i skrótu
  G -> G : tekst znika z pamięci
else polecenie
  G -> R : tekst, źródło: głos
  R -> R : poprawa nazw i liczb
  opt to nie jest gotowe zdanie
    R -> M : polecenie i narzędzia
    M --> R : wybór narzędzia
  end
  opt poziom 2 bez stałej zgody
    R --> G : pytanie
    G --> U : „Zamknąć Spotify?”
    U -> G : „tak, zamknij”
    G -> R : zgoda na to jedno działanie
  end
  R -> D : wywołanie
  D --> R : wynik
  R --> G : krótka odpowiedź
  G --> U : głos V
end
@enduml
```

- **Program głosu** (`ProjectV.Voice`) działa w Windows, bo kontener nie ma mikrofonu. Uruchamia go i pilnuje program okna, tak jak węzła. Jest osobnym procesem, więc jego awaria nie zamyka paska ani modułów. To klient, a nie moduł: nie ma narzędzi i nie decyduje o zgodach.
- **Nic nie wychodzi na zewnątrz.** Modele mowy pobieramy raz, przy instalacji głosu. Dźwięk jest tylko w pamięci RAM.

## Dwa sposoby mówienia

**Skrót.** Krótkie naciśnięcie `Win + Alt + V` otwiera pasek do pisania, tak jak dziś. Przytrzymanie włącza mikrofon, a puszczenie wysyła polecenie. Rozpoznany tekst pojawia się w pasku, więc pył rośnie razem z nim. Pasek nadal służy tylko do wpisywania, po prostu głosem.

**Zwrot.** „Hej V, zapal światło” działa bez dotykania klawiatury, także jednym zdaniem. Po samym „hej V” V czeka 6 sekund na polecenie. Po odpowiedzi słucha jeszcze 6 sekund, więc „a teraz głośniej” nie wymaga zwrotu.

### Jak V ma rozpoznać zwrot

| Sposób | Za | Przeciw |
|---|---|---|
| **A. Mowa na tekst i szukanie zwrotu w tekście** (próbujemy pierwszy) | bez trenowania; nowy zwrot to wpis na liście; ten sam model, którego i tak używamy | rozpoznaje początek każdej wypowiedzi przy mikrofonie, więc częściej pracuje procesor; „hej V” może zapisać jako „hej, wi” albo „hej, fi” |
| B. Mały model wytrenowany na zwrot, [openWakeWord](https://github.com/dscripka/openWakeWord) | lekki, mowa na tekst rusza dopiero po zwrocie | polskiego gotowego modelu nie ma; trzeba go wytrenować na sztucznej mowie |

Sposób A jest realny, bo Parakeet [na dwóch wątkach procesora](https://csukuangfj.github.io/sherpa/onnx/pretrained_models/offline-transducer/nemo-transducer-models.html) przetwarza 3,8 s nagrania w ok. 0,15 s. To wynik autorów na innym komputerze. Działa tylko wtedy, gdy ktoś mówi, i sprawdza jedynie pierwsze 2 sekundy wypowiedzi. Oba sposoby porównamy na tych samych nagraniach.

Jeśli zwrot łapią też inne głosy, dojdzie filtr znanego głosu. Dla openWakeWord [wystarczają trzy nagrania](https://github.com/dscripka/openWakeWord/blob/main/docs/custom_verifier_models.md), ale autorzy zaznaczają, że to nie jest zabezpieczenie. Zgody nie mogą więc na nim polegać.

### Przyjmowane zapisy

**Ustalone** ([0045](decyzje/0045-warianty-zwrotu-i-dziennik.md)): po „hej” V przyjmuje „wi”, „fi”, „v” i „vi”. **Propozycja:** to samo działa po „cześć” i „ej”, a lista leży w ustawieniach, więc nowy zapis dopisuje się bez zmian w kodzie. Liczy się tylko całe słowo, żeby „hej, wiesz co” nie budziło V.

### Dziennik przebudzeń

**Ustalone:** V zapisuje, kiedy się przebudził i jakie hasło odczytał. **Propozycja** szczegółów:

| Kolumna | Przykład |
|---|---|
| kiedy | 18:04:12 |
| odczytane hasło | „hej fi” |
| co było dalej | polecenie „zamknij Spotify”, cisza albo niezrozumiałe |
| ocena | przycisk „To nie do ciebie” |

- Dziennik jest w Ustawieniach, obok wyłącznika słuchania. Zawiera tylko tekst, bez dźwięku.
- Wypowiedzi, które V nie obudziły, nie są zapisywane. Przebudzenia, do których nie doszło, pokaże więc tylko próba 4.1.
- Wpisy usuwa użytkownik jednym przyciskiem.
- Gdy ten sam zapis kilka razy dostanie ocenę „To nie do ciebie”, V proponuje usunięcie go z listy.

## Wybór narzędzi

| Część | Pierwszy wybór | Dlaczego | Rezerwa |
|---|---|---|---|
| Mowa na tekst | Parakeet TDT 0.6B v3, wersja int8, 640 MB na dysku | 7,3% błędnych słów po polsku w zbiorze FLEURS, licencja CC BY 4.0 | Whisper large-v3 turbo |
| Wykrywanie mowy | Silero VAD | mały, używany w przykładach sherpa-onnx | VAD oparty na głośności |
| Tekst na mowę | wybór na słuch: Piper ([cztery polskie głosy](https://huggingface.co/rhasspy/piper-voices/tree/7fb40b320b8e58e32cd7a345137cced4610b0c46/pl/pl_PL)) albo Supertonic 3 ([polski i 10 głosów](https://pypi.org/project/supertonic/1.2.2/)) | oba działają na procesorze | głosy wbudowane w Windows |
| Uruchamianie | [sherpa-onnx dla .NET](https://www.nuget.org/packages/org.k2fsa.sherpa.onnx) | jedna biblioteka do wszystkiego, bez Pythona, Apache 2.0 | osobny proces w Pythonie |

Czego nie wybieramy:

- **Nemotron 3.5 ASR.** Pisze tekst na bieżąco, ale po polsku myli [15–20% słów](https://huggingface.co/nvidia/nemotron-3.5-asr-streaming-0.6b), czyli co najmniej dwa razy więcej niż Parakeet.
- **Słuchanie przez samą Gemmę.** Gemma 4 12B [przyjmuje dźwięk](https://ai.google.dev/gemma/docs/capabilities/audio?hl=pl), ale głos przestałby działać razem z modelem, czyli akurat podczas gry.

Supertonic ma licencję OpenRAIL-M z ograniczeniami użycia, więc przed wyborem trzeba ją przeczytać. Modele nie trafiają do repozytorium.

## Ile to potrwa

Szacunek dla krótkiego polecenia, do sprawdzenia w próbie:

| Krok | Czas |
|---|---|
| cisza, po której V uznaje, że skończono mówić | ok. 0,6 s; przy skrócie zero, bo kończy go puszczenie klawiszy |
| mowa na tekst | ok. 0,2 s |
| model w stanie pełnym | 0,8 s, mediana z etapu 2 |
| pierwsze słowo odpowiedzi | ok. 0,3 s |
| **Razem** | **ok. 2 s, a gotowe zdanie ok. 1 s** |

## Nazwy, liczby i odmiana

To największe ryzyko etapu. Mowa na tekst zna polski, ale „Genshin”, „Factorio” czy „VS Code” może zapisać po swojemu. Gotowe zdania porównują dziś tekst słowo w słowo, więc w stanie „poza kartą” taki błąd zatrzyma polecenie.

- **Poprawa nazw.** Rdzeń zbiera nazwy, które V zna: programy, pokoje, urządzenia i rutyny. Podobnie brzmiące słowo zamienia na znaną nazwę. Gdy pasują dwie, pyta.
- **Własne poprawki.** „Nie dżenszin, tylko Genshin” zapisuje zamianę na stałe. Listę widać w Ustawieniach.
- **Liczby i znaki.** „Głośność na trzydzieści” musi trafić do zdania `głośność {percent}`, a wielka litera i kropka nie mogą przeszkadzać.

## Kiedy V mówi

- **Na głos odpowiada głosem, na pismo pismem.** Tekst jest zawsze także w rozmowie.
- **Krótko.** Czyta najwyżej dwa zdania, a resztę pokazuje: „Mam 84 pliki, listę widzisz w oknie.” Ścieżek, kodu i tabel nie czyta.
- **Daje sobie przerwać.** „Stop”, skrót albo nowe polecenie ucisza go od razu.
- **Przypomnienia** na głos to osobny wyłącznik, na start wyłączony.
- **Muzyka** cichnie, gdy V słucha i mówi, a potem wraca do poprzedniej głośności.

### Gdzie słychać V

**Ustalone** ([0046](decyzje/0046-gdzie-slychac-v.md)): V mówi przez bieżące urządzenie odtwarzające Windows, a „odpowiedz mi przez …” wskazuje inne. **Propozycja** szczegółów:

- „Odpowiedz mi przez głośniki” dotyczy jednej odpowiedzi. „Odpowiadaj mi przez głośniki” działa, dopóki użytkownik tego nie odwoła, np. „odpowiadaj normalnie”.
- Zmienia się tylko głos V. Gra, muzyka i urządzenie domyślne w Windows zostają bez zmian.
- Windows nazywa urządzenia po swojemu, więc za pierwszym razem V pyta, które z nich to „głośniki”, i zapamiętuje odpowiedź.
- Gdy wskazanego urządzenia nie ma, np. słuchawki są wyłączone, V mówi przez bieżące i to zaznacza.
- Zmiana urządzenia w Windows działa od następnej odpowiedzi, bez ponownego uruchamiania V.
- Oba zdania działają bez modelu.

## Zgoda głosem

- Samo „tak” nie wystarcza. Trzeba nazwać czynność, np. „tak, zamknij”. Słowo bierzemy z przycisku, który moduł i tak podaje w `button`.
- Zgoda działa tylko do 10 sekund po tym, jak V zadał to pytanie na głos, i tylko na to jedno działanie.
- „Nie” wystarcza samo. Cisza niczego nie zatwierdza, a pytanie czeka w powiadomieniu jak dotąd.
- Stałej zgody nie daje się głosem, tylko przyciskiem.
- V nie słucha zgody, gdy sam mówi, więc nie odpowie sobie na własne pytanie.

## Cudze głosy i dźwięk z głośników

Film, stream albo ktoś w pokoju też może powiedzieć „hej V”. Zwykłe działania da się cofnąć, a te z poziomu 2 pytają, więc szkoda jest mała. Mimo to:

- na słuchawkach dźwięk z komputera nie trafia do mikrofonu i problem znika;
- na głośnikach potrzebne jest usuwanie echa. V włącza je tylko wtedy, gdy dźwięk idzie przez głośniki. Windows 11 [ma je w systemie](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nn-audioclient-iacousticechocancellationcontrol), ale nie każdy mikrofon je obsługuje, więc sprawdzi to próba;
- słuchanie zwrotu można wyłączyć jednym kliknięciem, a skrót działa dalej. Przez cały czas słuchania widać to na ikonie w zasobniku.

Gdy trwa rozmowa na Discordzie, znajomi usłyszą polecenia. Zadanie 4.9 wycisza więc mikrofon w Discordzie, gdy użytkownik trzyma skrót. Przy budzeniu zwrotem usłyszą samo „hej V”.

## Próba przed etapem

Zadanie 4.1 to ok. 15 minut użytkownika i jeden zwykły wieczór w tle. Od wyniku zależy, czy budzenie zwrotem w ogóle budujemy.

| Co | Ile |
|---|---|
| „hej V”, „cześć V”, „ej V” | po 15 razy przy biurku i po 10 z drugiego końca pokoju, także przy muzyce |
| samo „V” | 15 razy przy biurku |
| polecenia z zestawu, z nazwami gier i programów | 30 zdań |
| zwykłe rozmowy, film i gra w tle | 3 godziny, zapisywane są tylko chwile, w których V uznał, że słyszy zwrot |
| zwrot, gdy z głośników leci film i gdy mówi sam V | po 10 razy |
| głosy V | 5 zdań każdym głosem, do wyboru na słuch |

Nagrania zostają na komputerze użytkownika, nie trafiają do repozytorium ani do rozmowy i znikają po próbie. To jedyny wyjątek od zasady, że nagrań nie zapisujemy, i wymaga zgody użytkownika.

**Progi:**

- zwrot wykryty co najmniej w 90% prób przy biurku i w 80% z drugiego końca pokoju;
- najwyżej jedna fałszywa reakcja na 3 godziny próby, a docelowo jedna dziennie;
- co najmniej 27 z 30 poleceń zapisanych tak, że V wykona to, o co chodziło.

Gdy zwrot nie przejdzie, zostaje skrót i szukamy dłuższego zwrotu. Mikrofon na wysięgniku zbiera głos głównie z bliska, więc próg z drugiego końca pokoju jest najbardziej zagrożony.

## Testy

- **Bez mikrofonu:** program głosu przyjmuje też plik dźwiękowy. Na GitHubie używamy zdań wygenerowanych głosem syntetycznym, a nie nagrań użytkownika.
- **Zestaw poleceń:** te same polecenia, które sprawdzają model, przechodzą przez głos. Różnica między pismem a głosem pokazuje błędy samej mowy.
- **Zgoda:** osobne testy na „tak”, „no tak”, „tak, tak”, na głos V z głośnika i na odpowiedź po 10 sekundach. Żaden z nich nie może nic zatwierdzić.
- **Bruno:** polecenie ze źródłem „głos” i odpowiedź do przeczytania.
