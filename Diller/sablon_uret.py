#!/usr/bin/env python3
"""
Koddaki Dil.M("...") metinlerinden gettext şablonunu (TrayRevive.pot) üretir ve her .po dosyasında eksik ya da
artık kalan metinleri listeler. Kullanım: python Diller/sablon_uret.py   (depo kökünden ya da Diller içinden)

Yeni metinleri bir .po dosyasına eklemek için gettext'in msgmerge aracı kullanılabilir:
    msgmerge --update --no-fuzzy-matching Diller/tr.po Diller/TrayRevive.pot
"""
import os, re, sys, glob, datetime

KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DILLER = os.path.join(KOK, 'Diller')
DESEN = re.compile(r'Dil\.M\(\s*"((?:[^"\\\n]|\\.)*)"')

def metinler():
    bulunan = {}
    for yol in sorted(glob.glob(os.path.join(KOK, '**', '*.cs'), recursive=True)):
        if os.sep + 'obj' + os.sep in yol or os.sep + 'bin' + os.sep in yol:
            continue
        goreli = os.path.relpath(yol, KOK).replace(os.sep, '/')
        with open(yol, encoding='utf-8') as f:
            for no, satir in enumerate(f, 1):
                for m in DESEN.finditer(satir):
                    bulunan.setdefault(m.group(1), []).append(f'{goreli}:{no}')
    return bulunan

def po_oku(yol):
    kayit, id_, alan, t = {}, None, None, ''
    def bitir():
        nonlocal id_, t, alan
        if alan == 'msgstr' and id_:
            kayit[id_] = t
        if alan == 'msgid':
            id_ = t
        t, alan = '', None
    with open(yol, encoding='utf-8') as f:
        for s in f:
            s = s.strip()
            if s.startswith('msgid '):
                bitir(); alan = 'msgid'; t = s[7:-1]
            elif s.startswith('msgstr '):
                bitir(); alan = 'msgstr'; t = s[8:-1]
            elif s.startswith('"') and alan:
                t += s[1:-1]
            elif not s or s.startswith('#'):
                if alan == 'msgstr': bitir()
    bitir()
    return kayit

def main():
    m = metinler()
    simdi = datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%d %H:%M+0000')
    with open(os.path.join(DILLER, 'TrayRevive.pot'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('msgid ""\nmsgstr ""\n'
                '"Project-Id-Version: TrayRevive\\n"\n'
                f'"POT-Creation-Date: {simdi}\\n"\n'
                '"MIME-Version: 1.0\\n"\n'
                '"Content-Type: text/plain; charset=UTF-8\\n"\n'
                '"Content-Transfer-Encoding: 8bit\\n"\n\n')
        for metin, yerler in m.items():
            for y in yerler:
                f.write(f'#: {y}\n')
            f.write(f'msgid "{metin}"\nmsgstr ""\n\n')
    print(f'TrayRevive.pot: {len(m)} metin')
    for po in sorted(glob.glob(os.path.join(DILLER, '*.po'))):
        k = po_oku(po)
        eksik = [x for x in m if not k.get(x)]
        artik = [x for x in k if x and x not in m]
        print(f'{os.path.basename(po)}: {len(m) - len(eksik)}/{len(m)} çevrili, {len(eksik)} eksik, {len(artik)} artık')
        for x in eksik[:20]:
            print('   eksik:', x[:80])
    return 0

if __name__ == '__main__':
    sys.exit(main())
