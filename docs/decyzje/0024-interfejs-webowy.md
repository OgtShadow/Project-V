# 0024. Interfejs w technologii webowej

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Trzeba było wybrać, w czym powstaną pasek i okno. Rozstrzyga to pytanie U5.

## Decyzja
Interfejs powstaje w technologii webowej wewnątrz programu dla Windows. Użytkownik wskazał, że ułatwi to integrację z innymi urządzeniami.

## Rozważane opcje
Samo WPF: wcześniejsza propozycja Claude'a. Zużywa mniej pamięci, ale czat i animacje robi się w nim trudniej, a okna nie da się pokazać na innym urządzeniu.

## Skutki
W jednym programie są dwie technologie, a zużycie pamięci będzie większe. Użycie WebView2 i jednego wspólnego interfejsu to na razie propozycja. Ta decyzja nie otwiera portu w sieci domowej: rdzeń nadal działa tylko na `127.0.0.1`, a dostęp z innych urządzeń wymaga osobnej decyzji.
