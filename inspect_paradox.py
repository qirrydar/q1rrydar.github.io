"""Inspect Paradox 7 table headers without opening or decoding data pages."""

import argparse
import json
import struct
from pathlib import Path


FIELD_TYPES = {
    1: "Alpha",
    3: "Short",
    4: "Long",
    6: "Number",
    9: "Logical",
    13: "Memo",
    21: "Timestamp",
    22: "AutoIncrement",
}


def inspect_table(path):
    with path.open("rb") as table:
        prefix = table.read(0x78)
        if len(prefix) < 0x78 or prefix[0x39] != 12 or prefix[4] not in (0, 2):
            raise ValueError("Ожидался заголовок таблицы Paradox 7")
        record_size, header_size = struct.unpack_from("<HH", prefix)
        field_count, key_count = struct.unpack_from("<HH", prefix, 0x21)
        names_offset = len(prefix) + 6 * field_count + 4 + 261
        if not record_size or not field_count or key_count > field_count:
            raise ValueError("Некорректный размер записи или число полей")
        if not names_offset < header_size:
            raise ValueError("Описания полей выходят за пределы заголовка")
        header_tail = table.read(header_size - len(prefix))
        if len(header_tail) != header_size - len(prefix):
            raise ValueError("Заголовок обрезан")

    fields = []
    position = names_offset - len(prefix)
    for index in range(field_count):
        end = header_tail.find(b"\0", position)
        if end <= position:
            raise ValueError("Имя поля пустое или не завершено")
        field_type, size = struct.unpack_from("BB", header_tail, 2 * index)
        fields.append({
            "name": header_tail[position:end].decode("ascii"),
            "type": FIELD_TYPES.get(field_type, "Unknown"),
            "type_code": field_type,
            "size_descriptor": size,
            "primary_key": index < key_count,
        })
        position = end + 1

    protection = struct.unpack_from("<I", prefix, 0x25)[0]
    if protection == 0xFF00FF00:
        protection = struct.unpack_from("<I", prefix, 0x5C)[0]

    return {
        "file": path.name,
        "records_in_header": struct.unpack_from("<I", prefix, 6)[0],
        "record_size": record_size,
        "header_size": header_size,
        "block_size": prefix[5] * 1024,
        "codepage_in_header": struct.unpack_from("<H", prefix, 0x6A)[0],
        "encrypted_data": bool(protection),
        "companions": sorted(
            sibling.name
            for sibling in path.parent.iterdir()
            if sibling.is_file()
            and sibling.stem.casefold() == path.stem.casefold()
            and sibling.suffix.casefold() != ".db"
        ),
        "fields": fields,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("database", type=Path, help="Каталог с файлами .DB")
    parser.add_argument("tables", nargs="*", help="Имена таблиц без расширения")
    args = parser.parse_args()
    try:
        wanted = {name.casefold() for name in args.tables}
        paths = sorted(
            path for path in args.database.iterdir()
            if path.is_file() and path.suffix.casefold() == ".db"
        )
        missing = wanted.difference(path.stem.casefold() for path in paths)
        if missing:
            parser.error("Таблицы не найдены: " + ", ".join(sorted(missing)))
        selected = [path for path in paths if not wanted or path.stem.casefold() in wanted]
        if not selected:
            parser.error("В каталоге нет файлов .DB")
        results = [inspect_table(path) for path in selected]
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")
    print(json.dumps(results, ensure_ascii=True, indent=2))


if __name__ == "__main__":
    main()
