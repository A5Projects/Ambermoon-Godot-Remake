"""Rebuild Godot's compact soundtrack from the read-only Lab's SonicArranger WAV renders."""
import json
import subprocess
from pathlib import Path

PORT = Path(__file__).resolve().parents[2]
SOURCE = PORT.parent / "Ambermoon-Remaster-Lab" / "amberdata"
OUTPUT = PORT / "game" / "audio"


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    songs = json.loads((SOURCE / "gamedata/songs.json").read_text(encoding="utf-8-sig"))["songs"]
    titles = {}
    for song in songs:
        filename = f"song_{song['id']:03}.ogg"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(SOURCE / song["file"]),
                        "-c:a", "libvorbis", "-q:a", "5", "-metadata", f"title={song['title']}",
                        str(OUTPUT / filename)], check=True)
        titles[song["id"]] = song["title"]
    (OUTPUT / "catalog.json").write_text(json.dumps(titles, indent=1) + "\n", encoding="utf-8")
    print(f"{len(titles)} songs.")


if __name__ == "__main__":
    main()
