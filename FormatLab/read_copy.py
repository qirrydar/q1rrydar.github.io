"""Read an offline, unprotected FreeMeasures copy. Never edit a DB or overwrite an export."""
import argparse
import csv
import datetime as dt
import math
import struct
from pathlib import Path

NAMES = "ID DT Element Method MethodicName KalibrName Conc Razm Name Peak SKO BCorrect ProbopodID ProbaConc ProbaRazm ProbaSKO IsBlank UseBlankSamples".split()
DESCRIPTORS = bytes.fromhex("1604150801020132013201320608010a013203020608090104040608010a060809010901")
COLUMNS = "ID DT Name Element Conc Razm SKO ProbaConc ProbaRazm".split()
SLICES = {}
offset = 0
for name, width in zip(NAMES, DESCRIPTORS[1::2]):
    SLICES[name] = slice(offset, offset + width)
    offset += width


def check(ok, message):
    if not ok:
        raise ValueError(message)


def number(raw):
    if not any(raw):
        return None
    bits = int.from_bytes(raw, "big")
    bits ^= (1 << 63) if raw[0] >= 128 else (1 << 64) - 1
    value, = struct.unpack(">d", bits.to_bytes(8, "big"))
    check(math.isfinite(value), "Некорректное число")
    return value


def decode(record, encoding):
    result = {}
    for field in COLUMNS:
        raw = record[SLICES[field]]
        if field == "ID":
            value = int.from_bytes(raw, "big") - (1 << 31)
            check(value > 0, "Некорректный ID")
        elif field in ("Conc", "SKO", "ProbaConc", "DT"):
            value = number(raw)
            if field == "DT" and value is not None:
                check(value.is_integer(), "Дата с дробными миллисекундами")
                value = (dt.datetime.min + dt.timedelta(milliseconds=value, days=-1)).isoformat(" ")
        else:
            value = raw.rstrip(b"\0").decode(encoding)
            check("\0" not in value, "Повреждённая строка")
        result[field] = value
    return result


def read_copy(path, encoding):
    with path.open("rb") as f:
        h = f.read(2048)
        check(len(h) == 2048 and h[57] in (11, 12), "Неподдерживаемый заголовок")
        check(h[:6] == bytes.fromhex("130100080002") and h[33:37] == bytes.fromhex("12000100"),
              "Ожидалась индексированная FreeMeasures с записями по 275 байт")
        start = 311 if h[57] == 11 else 493
        check(h[120:156] == DESCRIPTORS and h[start:].startswith(("\0".join(NAMES)+"\0").encode("ascii")),
              "Схема отличается от FreeMeasures")
        flag, = struct.unpack_from("<I", h, 37)
        if flag == 0xFF00FF00:
            flag, = struct.unpack_from("<I", h, 92)
        if flag:
            raise PermissionError("Таблица защищена. Чтение остановлено на заголовке. Используйте BDE или выгрузку КВАНТ.")
        count, used, allocated, current, last = struct.unpack_from("<IHHHH", h, 6)
        check(count <= 50000 and used <= allocated and f.seek(0, 2) == 2048 * (1 + allocated),
              "Размер файла или число строк не поддерживается")
        seen, rows, previous = set(), [], 0
        while current:
            check(current <= allocated and current not in seen, "Ошибка цепочки блоков")
            seen.add(current)
            f.seek(current * 2048)
            block = f.read(2048)
            check(len(block) == 2048, "Неполный блок")
            following, back, end = struct.unpack_from("<HHh", block)
            check(back == previous and end % 275 == 0 and -275 <= end <= 6 * 275, "Ошибка заголовка блока")
            for pos in range(6, 7 + end, 275):
                row = decode(block[pos:pos+275], encoding)
                check(not rows or row["ID"] > rows[-1]["ID"], "Нарушена последовательность ID")
                rows.append(row)
                check(len(rows) <= count, "Лишние записи")
            previous, current = current, following
        check(len(rows) == count and len(seen) == used and previous == last, "Не совпали счётчики записей и блоков")
        return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--encoding", required=True, choices=["cp1251", "cp1252"])
    args = parser.parse_args()
    try:
        check(args.output.suffix.lower() == ".csv", "Выберите новый файл CSV")
        rows = read_copy(args.source, args.encoding)
        check(rows, "Таблица пуста")
        with args.output.open("x", encoding="utf-8-sig", newline="") as stream:
            writer = csv.DictWriter(stream, COLUMNS, delimiter=";")
            writer.writeheader()
            writer.writerows(rows)
        print("Записей:", len(rows))
    except (ValueError, OSError, OverflowError) as error:
        parser.exit(1, str(error) + "\n")
