# <img src="docs/logo.png" width="38" alt=""> KeyTrim

**Edytor makr klawiatury i myszy dla Windows 10 i 11.** Nagraj sekwencję, przytnij ją na osi czasu i uruchamiaj jednym skrótem. Możesz edytować czas przytrzymania i przerwy w milisekundach, łączyć nagrania i wymieniać się plikami `.keytrim`.

[Strona programu i pobieranie](https://keytrim.carvedhill64.chatgpt.site/) · [Wydanie 1.2.2 na GitHubie](https://github.com/gabrielgbur-netizen/KeyTrim/releases/tag/v1.2.2) · [Instrukcja budowania](#kompilacja-ze-źródeł) · [Zasady i prywatność](ZASADY.txt) · [Licencja MIT](LICENSE.txt)

![KeyTrim z przykładowym nagraniem na osi czasu](docs/KeyTrim.png)

## Przed pobraniem

| Plik | Przeznaczenie |
| --- | --- |
| `KeyTrim-Setup.exe` | Instalacja na bieżącym koncie Windows z wyborem języka |
| `KeyTrim.exe` | Uruchomienie bez instalacji |
| `KeyTrim-Source.zip` | Kod źródłowy wydania wraz z testami i instrukcjami |

Pliki EXE w wersji 1.2.2 nie mają podpisu cyfrowego wydawcy. [Microsoft Defender SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) może wyświetlić ostrzeżenie lub zablokować uruchomienie. Zachowaj włączoną ochronę systemu. Możesz przejrzeć kod, samodzielnie zbudować aplikację i porównać sumy SHA-256 z plikiem [SHA256SUMS.txt](SHA256SUMS.txt).

**Podczas nagrywania nie wpisuj haseł ani prywatnych danych.** Po uruchomieniu nagrywania aplikacja rejestruje również działania w innych oknach. F8 kończy nagranie, Esc przerywa odtwarzanie, a Ctrl + Shift + F12 wyłącza skróty. Przejrzyj obce makra przed uruchomieniem.

## Wersja 1.2.2

Po maksymalizacji okno dopasowuje się do obszaru roboczego bieżącego monitora. Pasek stanu i pole testowe pozostają nad paskiem zadań. Przy długich nagraniach oś pomija rysowanie niewidocznych fragmentów i nakładających się znaczników w tym samym pikselu. Przybliż widok, by rozdzielić gęsto ułożone akcje. Wszystkie akcje pozostają w nagraniu.

W pliku **KeyTrim-Dla-AI.txt** znajdziesz gotową wiadomość do kolejnego programisty lub asystenta AI, opis plików i instrukcję sprawdzania zmian.

Na górze okna wybierzesz **Tworzenie** i **Łączenie**. Ctrl + Tab zmienia zakładkę.

- W zakładce Łączenie wybierz zapisane nagrania z biblioteki lub użyj przycisku „+ Dodaj makro”. Wpisz liczbę odtworzeń w każdym wierszu, np. 10 w pierwszym i 5 w drugim. Strzałki zmieniają kolejność. Przerwa w ms występuje między kolejnymi odtworzeniami, także w obrębie pojedynczego wiersza. Do czasu wlicza się cisza na obu końcach każdego nagrania. Po ostatnim odtworzeniu nie ma dodatkowej przerwy.
- „Odtwórz” uruchamia kolejkę po odliczaniu, Esc ją zatrzymuje. „Połącz i zapisz” tworzy niezależne makro, które możesz przyciąć lub przypisać do skrótu. Nawet jeśli usuniesz źródła, gotowe nagranie nadal działa. Gdy ponownie otworzysz zapisany układ w Łączeniu, jego wiersze odwołają się do aktualnych wersji źródeł. Ręczna zmiana osi wynikowego makra usuwa jego powiązanie z układem. Maksymalnie 9999 powtórzeń na wiersz oraz 10 godzin i 250 000 zdarzeń na sekwencję.
- Magnes obok przycinania przyciąga granice do początku i końca wciśnięcia. Alt tymczasowo wyłącza przyciąganie. Prawa granica tuż przed nowym wciśnięciem pomija ten przycisk. Wybór magnesu jest zapamiętywany.
- Po włączeniu „Ruchu kursora” możesz włączyć poniżej „Powrót kursora”. Domyślnie kursor wraca do pozycji z początku nagrania. Dla starszych makr z ruchem używana jest pierwsza zarejestrowana pozycja. W ustawieniach można wybrać pozycję sprzed odtwarzania. Kursor wraca raz po poprawnym zakończeniu całej sekwencji. Esc przerywa bez dodatkowego ruchu.
- Przezroczysta nakładka odtwarzania w lewym górnym rogu pokazuje najwyżej cztery przyciski. Po piątym wciśnięciu pierwsza ikona znika. Liczby między ikonami oznaczają odstępy od poprzedniego wciśnięcia, a pod symbolami czas trzymania. Po prawej widać czas bieżący i całkowity. Ikony pojawiają się płynnie. Podczas nagrywania widoczny jest osobny licznik z przyciskiem Stop.
- Kliknij kosz przy przykładzie „Powitanie”, aby go usunąć. W ustawieniach możesz ponownie włączyć „Pokaż makro przykładowe”.

## Udostępnianie makr

**Eksportuj** tworzy czytelny plik .keytrim z całym wybranym nagraniem lub kolejką. Aby przekazać fragment, najpierw użyj „Przytnij”. Przed udostępnieniem sprawdź, czy nie zawiera poufnych informacji. Pliki eksportu są niezależne od lokalnego zabezpieczenia biblioteki Windows. Zawierają nazwę, czasy, klawisze, pozycje i zdarzenia myszy. Skróty, ustawienia i identyfikatory źródeł pozostają lokalne.

Odbiorca wybiera **Importuj** w KeyTrim 1.2 i otwiera plik jako szkic. Import nie włącza skrótów i nie odtwarza nagrania. Przejrzyj zdarzenia i użyj Podglądu, zanim uruchomisz makro z zaufanego źródła. **Zapisz** dodaje kopię do biblioteki.

## Nowości w 1.1

Wybierz język w instalatorze lub w ustawieniach pod ikoną koła zębatego. Dostępne są polski, angielski, niemiecki i hiszpański. W ustawieniach wybierzesz także czas odliczania do nagrywania i odtwarzania oraz rejestrowanie ruchu kursora. Domyślne odliczanie wynosi 2 s.

Na osi czasu złap środek bloku klawisza lub przycisku myszy, by go przesunąć. Przeciągnij krawędź, by zmienić czas trzymania. Dwuklik otwiera tryb precyzyjny. Kliknięcie liczby ms pozwala ustawić przerwę po zwolnieniu poprzedniego przycisku na tej samej ścieżce. Liczba ujemna oznacza nakładanie się wciśnięć. Odstęp liczy się od początku poprzedniej akcji. Zmiana odstępu lub przerwy przesuwa również kolejne akcje. Enter zatwierdza, Esc anuluje, Ctrl + Z cofa. Zaznaczanie działa na pasku klawiszy pod osią.

Jeśli istnieje biblioteka KeyStrike, a KeyTrim nie ma jeszcze własnej, obie wersje korzystają z tych samych makr. Zmiany w takiej bibliotece są wspólne.

Lokalny edytor makr klawiatury i myszy dla Windows 10 i 11. Wymaga .NET Framework 4.7.2 lub nowszego.

## Uruchamianie

- KeyTrim.exe działa bez instalacji.
- KeyTrim-Setup.exe zawiera aplikację, licencję, zasady prywatności i archiwum KeyTrim-Source.zip. Wystarczy sam instalator.
- Instalacja dotyczy bieżącego konta. Pliki trafiają do %LOCALAPPDATA%\Programs\KeyTrim. Program można odinstalować w systemowych ustawieniach aplikacji.
- Pliki nie mają podpisu certyfikatem wydawcy. Nie wyłączaj zabezpieczeń Windows.

## Pierwsze makro

1. Na przykładzie „Powitanie” przeciągnij po klawiszach od pierwszego c do ostatniego c. Kliknij Przytnij. Użyj spacji, żeby zobaczyć przebieg na osi. Ctrl + Z cofa przycięcie, Ctrl + Y ponawia.
2. Aby nagrać własne makro, kliknij Nagraj, następnie Rozpocznij. Masz 2 sekundy na zmianę okna. Nagrywanie obejmuje inne programy. Nie wpisuj danych poufnych. F8 lub Stop kończy nagranie. Automatyczny limit wynosi 30 minut lub 250 000 zdarzeń.
3. Przeciągnij uchwyty na osi lub wskaż pierwszą akcję i kliknij ostatnią z wciśniętym Shiftem. Kółko przybliża, Shift z kółkiem przewija, prawy przycisk zaznacza całość. Można też wpisać granice w sekundach. I oraz O ustawiają początek i koniec w pozycji białego wskaźnika. Przytnij zachowuje zaznaczoną część.
4. Odstęp to czas między początkami kolejnych akcji. Trzymanie mierzy czas od wciśnięcia do zwolnienia, również dla przycisków myszy. Automatyczne powtórzenia Windows są odtwarzane w ramach jednego przytrzymania. Ruch kursora jest próbkowany i grupowany na osi. Wyłączenie ruchu pozostawia kliknięcia i przewijanie z pozycjami.
5. Odtwórz uruchamia zaznaczenie po 2 s w aktywnym oknie. Esc przerywa. Wybierz wcześniej odpowiednie okno, układ klawiatury i rozmieszczenie ekranów. Klawisze są odtwarzane jako wejście Windows, więc rezultat zależy od aplikacji, w tym od jej uprawnień. Programy z wyższymi uprawnieniami i niektóre gry mogą blokować symulowane wejście.
6. Zapisz makro. Kliknij Przypisz skrót, naciśnij wybrany klawisz lub kliknij przyciskiem myszy w ramce. Zatwierdź i włącz przełącznik. Po puszczeniu skrótu odtworzy się całe zapisane makro. Skróty działają poza edytorem i w polu testowym dla klawiatury. Wygodny wybór to F6. System może rezerwować wybrane kombinacje.
7. Ctrl + Shift + F12 wyłącza wszystkie skróty. Przypisania zapisują się, a aktywację powtarza się po uruchomieniu programu.

## Kompilacja ze źródeł

Sklonuj repozytorium lub rozpakuj ZIP. Potrzebujesz Windows, PowerShell, .NET SDK 8 lub nowszego, .NET Framework 4.7.2 lub nowszego oraz systemowego narzędzia makecab. Projekt nie pobiera paczek z internetu.

W PowerShell przejdź do katalogu repozytorium lub do rozpakowanego folderu z plikiem `Build.ps1`. Wykonaj kolejne polecenia po pomyślnym zakończeniu poprzedniego.

```powershell
.\Build.ps1 -Tests
.\build\Checks.exe
.\build\Checks.exe timeline
.\Package.ps1 -TestUI
.\build\SetupChecks.exe
.\Package.ps1
```

Wynik znajdziesz w folderze `build`. Pliki programu znajdują się w [KeyTrim](KeyTrim), instalator w [Setup](Setup), a testy w [Tests](Tests).

- Uruchom skrypt Build.ps1, aby zbudować aplikację w katalogu build.
- Build.ps1 -Tests buduje Checks.exe. Uruchom go z głównego katalogu projektu. Domyślne testy używają syntetycznych zdarzeń i tworzą podglądy w folderze build.
- Checks.exe timeline mierzy czas rysowania osi z 30 000 naciśnięć. Checks.exe window na chwilę otwiera okno testowe na każdym monitorze i sprawdza jego granice po maksymalizacji, minimalizacji i przywróceniu.
- Opcjonalny argument interactive dla Checks.exe otwiera okno testowe i wpisuje czesc wyłącznie w jego polu testowym. W czasie próby pozostaw okno na pierwszym planie.
- Package.ps1 buduje aplikację, archiwum źródeł i instalator. Package.ps1 -TestUI buduje osobny test widoków instalatora bez instalowania produktu.

## Licencja i dane

Kod i dokumentacja są dostępne na MIT. Zobacz LICENSE.txt oraz ZASADY.txt. Logo zostało stworzone przy pomocy ChatGPT. Nazwa i podobieństwo do cudzych znaków wymagają odrębnej oceny przy publikacji.
