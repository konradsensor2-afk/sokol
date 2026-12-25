# Sprawdza, że w folderze nie ma ani jednego pliku 64-bitowego, i pozwala wskazanym programom używać do 4 GB pamięci zamiast 2 GB.
import os, struct, sys
kat, duze = sys.argv[1], sys.argv[2:]
zle = n = 0
for r, _, fs in os.walk(kat):
    for f in fs:
        p = os.path.join(r, f)
        with open(p, 'rb') as h: b = bytearray(h.read())
        if b[:2] != b'MZ': continue
        o, = struct.unpack_from('<I', b, 60); masz, = struct.unpack_from('<H', b, o + 4); mag, = struct.unpack_from('<H', b, o + 24); n += 1
        if masz != 0x14c or mag != 0x10b: print('BŁĄD: nie jest 32-bitowy:', p, hex(masz), hex(mag)); zle = 1
        if f in duze:
            c, = struct.unpack_from('<H', b, o + 22); struct.pack_into('<H', b, o + 22, c | 0x20)
            with open(p, 'wb') as h: h.write(b)
            duze.remove(f)
if duze: print('BŁĄD: brak', duze); zle = 1
print('plików wykonywalnych:', n, '– wszystkie 32-bitowe' if not zle else '– ŹLE'); sys.exit(zle)
