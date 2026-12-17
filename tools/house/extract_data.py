"""Rebuild a language's data directory from Immersive Edition 1.2.0."""
import hashlib
import io
from pathlib import Path
import sys
import zipfile


def extract_language(source, cache, advanced=False, language="English"):
    data = source.read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    if digest != "d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a":
        raise ValueError("This slice requires the published 1.2.0 versions.dat")
    stream = io.BytesIO(data)

    def uint(size):
        return int.from_bytes(stream.read(size), "big")

    def string():
        length = shift = 0
        while True:
            part = uint(1)
            length |= (part & 127) << shift
            if not part & 128:
                return stream.read(length).decode()
            shift += 7

    versions = [(string(), string(), string(), uint(4), uint(1), uint(4))
                for _ in range(uint(2))]
    selected = next(i for i, v in enumerate(versions)
                    if v[1] == language and ("advanced" in v[2].lower()) == advanced)
    first = selected
    while versions[first][4]:
        first -= 1
    edition = "advanced" if advanced else "original-1.22"
    dest = (cache / digest / (edition + "-" + language.lower())).resolve()
    for i, (_, _, _, _, _, size) in enumerate(versions):
        payload = stream.read(size)
        if first <= i <= selected:
            with zipfile.ZipFile(io.BytesIO(payload)) as archive:
                for member in archive.infolist():
                    target = (dest / member.filename).resolve()
                    if not target.is_relative_to(dest):
                        raise ValueError(member.filename)
                    if member.is_dir():
                        continue
                    target.parent.mkdir(parents=True, exist_ok=True)
                    target.write_bytes(archive.read(member))
    return next(dest.rglob("Text.amb")).parent


def extract_english(source, cache, advanced=False):
    return extract_language(source, cache, advanced)


def original_english(source, cache):
    return extract_english(source, cache)


if __name__ == "__main__":
    print(extract_language(Path(sys.argv[1]), Path(sys.argv[2]), "--advanced" in sys.argv[3:],
                           "German" if "--german" in sys.argv[3:] else "English"))
