#!/usr/bin/env python3
"""Generuje ikonę aplikacji z projektu źródłowego App/poczta.svg.

Repozytorium zawiera tylko pliki tekstowe, więc binarne App/poczta.ico
i App/poczta.png powstają podczas budowania (lokalnie i w GitHub Actions).
Rysunek poniżej odwzorowuje App/poczta.svg: granatowe tło, turkusowa
koperta i złota kropka. Po zmianie SVG zaktualizuj też ten skrypt.

Wymaga biblioteki Pillow:  python -m pip install Pillow
"""

from pathlib import Path
import xml.etree.ElementTree as ET

from PIL import Image, ImageDraw

KATALOG = Path(__file__).resolve().parent.parent
SVG = KATALOG / "App" / "poczta.svg"
ICO = KATALOG / "App" / "poczta.ico"
PNG = KATALOG / "App" / "poczta.png"

GRANAT = (5, 13, 29, 255)        # #050d1d
KOPERTA = (13, 33, 61, 255)      # #0d213d
TURKUS = (103, 232, 249, 255)    # #67e8f9
ZLOTO = (251, 191, 36, 255)      # #fbbf24

ROZMIARY_ICO = [(16, 16), (24, 24), (32, 32), (48, 48),
                (64, 64), (128, 128), (256, 256)]


def rysuj_ikone(rozmiar: int = 256) -> Image.Image:
    """Rysuje ikonę w nadpróbkowaniu 4x i skaluje do zadanego rozmiaru."""
    skala = 4
    s = rozmiar * skala
    k = s / 256  # współrzędne projektu SVG (256x256) na piksele

    def p(*wartosci: float) -> list[float]:
        return [w * k for w in wartosci]

    obraz = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(obraz)
    d.rounded_rectangle(p(8, 8, 248, 248), radius=48 * k, fill=GRANAT)
    d.rounded_rectangle(p(36, 76, 220, 192), radius=16 * k,
                        fill=KOPERTA, outline=TURKUS, width=round(14 * k))
    d.line(p(44, 88, 128, 152, 212, 88), fill=TURKUS,
           width=round(14 * k), joint="curve")
    for x, y in ((44, 88), (212, 88)):  # zaokrąglone końce klapy koperty
        r = 7 * k
        d.ellipse([x * k - r, y * k - r, x * k + r, y * k + r], fill=TURKUS)
    d.ellipse(p(178, 32, 230, 84), fill=ZLOTO, outline=GRANAT,
              width=round(8 * k))
    return obraz.resize((rozmiar, rozmiar), Image.LANCZOS)


def main() -> None:
    ET.parse(SVG)  # źródło SVG musi istnieć i być poprawnym XML
    ikona = rysuj_ikone(256)
    ikona.save(PNG)
    ikona.save(ICO, format="ICO", sizes=ROZMIARY_ICO)
    print(f"Wygenerowano {ICO.relative_to(KATALOG)} i {PNG.relative_to(KATALOG)}")


if __name__ == "__main__":
    main()
