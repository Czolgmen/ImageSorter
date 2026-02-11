# ImageSorter

Konsolowa aplikacja do monitorowania folderu ze zdjeciami i segregowania ich do dwoch struktur:

- `by-date/rok/miesiac/dzien`
- `by-location/kraj/miejscowosc`

Program dziala rekursywnie oraz odczytuje zdjecia znajdujace sie w `ZIP` i `TAR`.
Domyslnie nie odwzorowuje podkatalogow z folderu zrodlowego w katalogu docelowym.

## Uruchomienie

```bash
dotnet run --project ImageSorter.csproj -- <sourceRoot> <outputRoot>
```

Opcjonalne flagi:

- `--no-initial-scan` - pomija pelny skan przy starcie i dziala tylko na zmianach.
- `--no-archives` - pomija przetwarzanie `ZIP/TAR`.
- `--preserve-subdirectories` - zachowuje strukture podkatalogow z folderu zrodlowego:
  - `by-date/<folder-zrodlowy>/rok/miesiac/dzien`
  - `by-location/<folder-zrodlowy>/kraj/miejscowosc`

## Wymagania danych

- Data i GPS sa pobierane z EXIF.
- Lokalizacja (kraj/miejscowosc) jest wyznaczana reverse geocodingiem na podstawie GPS.
