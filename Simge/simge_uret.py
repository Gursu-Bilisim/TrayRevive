"""TrayRevive simgesini üretir: kalkan içinde dönen ok.

Çıktılar (betiğin yanına):
  TrayRevive.ico         exe ve pencereler için, 16-256 piksel, camgöbeği
  TrayRevive_256.png     README ve GitHub için
  Renkler/<takım>.ico    tepsi simgesi için renk takımları, 16-48 piksel; program görev çubuğu
                         temasına göre (açık ya da koyu) ayarlarda seçilen takımı kullanır

Her boyut ayrı çizilir. 64 piksele kadar kalkanın kenarı tam piksellere oturtulur; tek bir büyük
resmi küçültmek tepside bulanık bir simge verir.

Gereken: pip install cairocffi
Kullanım: python simge_uret.py
"""
import io
import math
import os
import struct


import cairocffi as cairo

BOYUTLAR = [16, 20, 24, 32, 40, 48, 64, 128, 256]
TEPSI_BOYUTLARI = [16, 20, 24, 32, 40, 48]   # tepsi en çok 48 pikseli kullanır (300% ölçek)

def renk(onalti):
    return tuple(int(onalti[i:i + 2], 16) / 255 for i in (1, 3, 5))


# Renk takımları: dış çizgi, dolgu üst, dolgu alt, iç kenar parıltısı, ok.
# Adlar programdaki ayarlarla aynı olmalı (Arayuz\UygulamaSimgesi.cs, Takimlar).
RENKLER = {
    'camgobegi': ('#064E4A', '#2CC7B4', '#0B8C83', '#B8F5EC', '#FFFFFF'),
    'mavi': ('#0F3D87', '#4099F5', '#1761CC', '#B3D9FF', '#FFFFFF'),
    'kehribar': ('#7A3A00', '#FFB52E', '#E07B00', '#FFE7B0', '#FFFFFF'),
    'koyugri': ('#141414', '#5E5E5E', '#383838', '#A0A0A0', '#FFFFFF'),   # açık görev çubuğu için sade
    'acikgri': ('#9A9A9A', '#FFFFFF', '#DEDEDE', '#FFFFFF', '#262626'),   # koyu görev çubuğu için sade
}
VARSAYILAN = 'camgobegi'
KENAR = UST = ALT = PARILTI = OK = None


def takim_sec(ad):
    global KENAR, UST, ALT, PARILTI, OK
    KENAR, UST, ALT, PARILTI, OK = (renk(r) for r in RENKLER[ad])


takim_sec(VARSAYILAN)


def kalkan(c, sol, sag, ust, alt, kemer):
    """Kalkan yolu: üst kenar ortada hafif kemerli, yanlar düz iner, alt sivri uçla biter."""
    orta = (sol + sag) / 2
    gen = sag - sol
    omuz = ust + kemer
    bel = ust + (alt - ust) * 0.50
    c.move_to(sol, omuz)
    c.curve_to(sol + gen * 0.22, omuz, orta - gen * 0.18, ust, orta, ust)
    c.curve_to(orta + gen * 0.18, ust, sag - gen * 0.22, omuz, sag, omuz)
    c.line_to(sag, bel)
    c.curve_to(sag, bel + (alt - bel) * 0.55, orta + gen * 0.20, alt - (alt - bel) * 0.10, orta, alt)
    c.curve_to(orta - gen * 0.20, alt - (alt - bel) * 0.10, sol, bel + (alt - bel) * 0.55, sol, bel)
    c.close_path()


def ciz(S):
    yuzey = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S)
    c = cairo.Context(yuzey)
    kucuk = S <= 24

    # Kalkan sınırları; küçük boyutlarda tam piksellere oturur
    if kucuk:
        sol, sag, ust, alt = 2, S - 2, 1, S - 0.6
        kemer = 1 if S < 24 else 1.5
        kenar = 1.0
    elif S <= 64:
        sol, sag, ust, alt = round(S * 0.125), S - round(S * 0.125), round(S * 0.055), S * 0.955
        kemer = round(S * 0.065)
        kenar = max(1, round(S / 26))
    else:
        sol, sag, ust, alt = S * 0.125, S * 0.875, S * 0.055, S * 0.955
        kemer = S * 0.065
        kenar = S / 26

    # Dış çizgi: koyu kalkan, içine kenar kadar içeriden açık dolgu (çizgi pikselleri bulanıklaştırmasın)
    kalkan(c, sol, sag, ust, alt, kemer)
    c.set_source_rgb(*KENAR)
    c.fill()
    kalkan(c, sol + kenar, sag - kenar, ust + kenar, alt - kenar * 1.35, kemer)
    d = cairo.LinearGradient(0, ust, 0, alt)
    d.add_color_stop_rgb(0, *UST)
    d.add_color_stop_rgb(1, *ALT)
    c.set_source(d)
    c.fill_preserve()
    if not kucuk:
        c.set_source_rgba(*PARILTI, 0.45)
        c.set_line_width(kenar * 0.55)
        c.save()
        c.clip()
        kalkan(c, sol + kenar, sag - kenar, ust + kenar, alt - kenar * 1.35, kemer)
        c.stroke()
        c.restore()
    c.new_path()

    # Dönen ok: saat yönünde, sağ üstte açık bırakılmış bir yay ve yayın başındaki ok başı
    m, cy = S / 2, S * 0.46
    R = S * 0.215 if S > 24 else S * 0.2
    w = max(1.5, S * 0.075)
    bas, son = math.radians(-55), math.radians(230)
    c.set_source_rgb(*OK)
    c.set_line_width(w)
    c.arc(m, cy, R, bas, son)
    c.stroke()
    x, y = m + R * math.cos(bas), cy + R * math.sin(bas)
    tx, ty = -math.sin(bas), math.cos(bas)        # yayın saat yönündeki teğeti
    nx, ny = math.cos(bas), math.sin(bas)         # yarıçap yönü
    h, g = w * 2.0, w * 1.4
    c.move_to(x - tx * h * 0.15 + nx * g, y - ty * h * 0.15 + ny * g)
    c.line_to(x - tx * h * 0.15 - nx * g, y - ty * h * 0.15 - ny * g)
    c.line_to(x - tx * h, y - ty * h)
    c.close_path()
    c.fill()

    yuzey.flush()
    return yuzey


def bgra_on_carpimsiz(yuzey):
    """Cairo ARGB32 ön çarpımlıdır; ICO'nun DIB biçimi ön çarpımsız BGRA ister."""
    S = yuzey.get_width()
    adim = yuzey.get_stride()
    ham = bytes(yuzey.get_data())
    satirlar = []
    for y in range(S):
        satir = bytearray()
        for x in range(S):
            b, g, r, a = ham[y * adim + x * 4: y * adim + x * 4 + 4]
            if a and a < 255:
                b, g, r = (min(255, v * 255 // a) for v in (b, g, r))
            satir += bytes((b, g, r, a))
        satirlar.append(bytes(satir))
    return satirlar


def dib(yuzey):
    """32 bit BMP girdisi: BITMAPINFOHEADER (yükseklik iki katı), alttan üste pikseller, boş AND maskesi."""
    S = yuzey.get_width()
    satirlar = bgra_on_carpimsiz(yuzey)
    baslik = struct.pack('<IiiHHIIiiII', 40, S, S * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    pikseller = b''.join(reversed(satirlar))
    maske_satir = ((S + 31) // 32) * 4
    return baslik + pikseller + bytes(maske_satir * S)


def png(yuzey):
    t = io.BytesIO()
    yuzey.write_to_png(t)
    return t.getvalue()


def ico_yaz(yol, yuzeyler):
    # 256 piksel PNG olarak (Vista ve sonrası), küçükler her araçla uyumlu olsun diye BMP olarak
    girdiler = [(y.get_width(), png(y) if y.get_width() >= 256 else dib(y)) for y in yuzeyler]
    cikti = struct.pack('<HHH', 0, 1, len(girdiler))
    konum = 6 + 16 * len(girdiler)
    for S, veri in girdiler:
        cikti += struct.pack('<BBBBHHII', S % 256, S % 256, 0, 0, 1, 32, len(veri), konum)
        konum += len(veri)
    cikti += b''.join(v for _, v in girdiler)
    with open(yol, 'wb') as f:
        f.write(cikti)


if __name__ == '__main__':
    burasi = os.path.dirname(os.path.abspath(__file__))
    takim_sec(VARSAYILAN)
    yuzeyler = [ciz(S) for S in BOYUTLAR]
    ico_yaz(os.path.join(burasi, 'TrayRevive.ico'), yuzeyler)
    yuzeyler[-1].write_to_png(os.path.join(burasi, 'TrayRevive_256.png'))
    klasor = os.path.join(burasi, 'Renkler')
    os.makedirs(klasor, exist_ok=True)
    for ad in RENKLER:
        takim_sec(ad)
        ico_yaz(os.path.join(klasor, ad + '.ico'), [ciz(S) for S in TEPSI_BOYUTLARI])
    print('Yazıldı: TrayRevive.ico, TrayRevive_256.png, Renkler/' + ', '.join(RENKLER))
