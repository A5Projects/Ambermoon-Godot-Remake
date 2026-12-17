# Amiga soundtrack

The 35 mono soundtrack renders come from the read-only Ambermoon Remaster Lab export of Matthias Steinwachs’s original Amiga score. The Godot port packages them as Ogg Vorbis at the original 22,050 Hz. To rebuild with FFmpeg on the path, run `python tools/audio/import_soundtrack.py` from the port folder.

Each map uses its music index from the world atlas. Walking on a world surface plays “Plodding along”. Flight plays “Chicken soup”. The song continues through a map boundary with the same cue. Map changes between different songs crossfade over 0.45 seconds. Music, interface effects and distance-based footsteps have separate mixer buses and volume controls under F10.

The audio playtest checks all 35 resources, records actual output samples from the three buses, exercises the mixer sliders and verifies several map transitions. To run it silently, use a game process with `--audio-driver Dummy -- --check=audio`.

The title’s **View Intro** plays one of the bundled English and German Advanced recordings. Run `python -B tools/intro/render.py` from the port to rebuild both from the published Immersive 1.2.0 data and its renderer in an isolated directory. The capture samples the original 320 × 200 player at 50 Hz. The video places the existing original intro theme one tick after the first frame. In Godot, the video uses the Music bus and the same −12 dB trim as the title music.
