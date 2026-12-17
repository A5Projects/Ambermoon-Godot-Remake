extends Node
## Inspect the actual window and its cellar viewport in a Windows export.

var destination := ""
@onready var tree := get_tree()
var film := false
var view: SubViewport
var cellar: Node3D

func _ready() -> void:
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--out="): destination = arg.trim_prefix("--out=")
        if arg == "--film": film = true
    call_deferred("run")

func frames(count: int) -> void:
    for i in count:
        await tree.process_frame

func key(code: Key, pressed: bool) -> void:
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    Input.parse_input_event(event)
    Input.flush_buffered_events()

func require(passed: bool, detail: String) -> bool:
    if passed:
        print(detail)
    else:
        push_error(detail)
        tree.quit(1)
    return passed

func save_frame(label: String) -> bool:
    await RenderingServer.frame_post_draw
    var pixels := view.get_texture().get_image()
    return require(pixels.save_png(destination.path_join(label + ".png")) == OK, "Captured " + label)

func mode(redrawn: bool) -> void:
    if cellar.RestoredArtwork != redrawn:
        key(KEY_B, true)
        await frames(1)
        key(KEY_B, false)
        await frames(2)

func run() -> void:
    if not require(not destination.is_empty() and DisplayServer.get_name() != "headless", "Rendered inspection needs --out and a game window."): return
    DirAccess.make_dir_recursive_absolute(destination)
    await frames(5)
    var views := get_parent().find_children("*", "SubViewport", true, false)
    var upper: SubViewport = views[0]
    view = views[1]
    var house = upper.get_child(0)
    cellar = view.get_child(0)
    house.RestorePose(Vector2i(2, 3), 3)
    key(KEY_A, true)
    await frames(3)
    key(KEY_A, false)
    await frames(3)
    # Acknowledge the first-visit Dusk Stone map text (which pauses world viewports while open).
    key(KEY_ENTER, true)
    await frames(1)
    key(KEY_ENTER, false)
    await frames(3)
    if not require(view.render_target_update_mode == SubViewport.UPDATE_ALWAYS, "Entered the cellar through the west stair."): return
    var normal_size := view.size
    var window := get_window()
    window.mode = Window.MODE_MAXIMIZED
    await frames(20)
    var expected := window.size
    print("Default world %s, maximized window %s, world %s, fitted area %s" % [normal_size, window.size, view.size, expected])
    if not require(normal_size == Vector2i(960, 600), "Default world renders at full 960 x 600 window behind the portrait overlay."): return
    if not require(absi(view.size.x - expected.x) <= 1 and absi(view.size.y - expected.y) <= 1, "Maximized 3D framebuffer matches the visible area."): return
    var maximized_size := view.size
    var eye := view.get_camera_3d()
    # Hold the eye fixed while turning by a small, known angle. The gameplay eye
    # stands one tenth of a cell behind the saved feet position.
    await mode(false)
    var heading := PI / 2.0
    var pivot := Vector2(3.4, 2.5)
    var angle_step := 0.0005
    var settings := FileAccess.open(destination.path_join("capture.json"), FileAccess.WRITE)
    settings.store_string(JSON.stringify({"window": [window.size.x, window.size.y], "frame": [view.size.x, view.size.y],
        "display": [expected.x, expected.y], "vertical_fov": eye.fov, "yaw_step": angle_step}))
    settings.close()
    for i in 12:
        var angle := heading + i * angle_step
        var feet := pivot + 0.1 * Vector2(sin(angle), -cos(angle))
        if not require(cellar.RestorePose(feet, angle, false), "Turn sample %d" % i): return
        await frames(1)
        if not await save_frame("turn-%02d" % i): return
    if not require(view.size == maximized_size, "Original art keeps the same render resolution."): return
    var redrawn_props: Node3D = cellar.get_node("Labyrinth/RedrawnObjects")
    var original_props: Node3D = cellar.get_node("Labyrinth/OriginalObjects")
    if not require(cellar.get_node_or_null("Labyrinth/RedrawnObjects/ModelFittings") == null,
            "Procedural 3D cellar ModelFittings are disabled."): return
    var fitting_types := {}
    var upright_count := 0
    for prop in redrawn_props.get_children():
        if not require(prop is Sprite3D, "Cellar scenery uses 2D Sprite3D billboards."): return
        if not require(prop.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_OFF, "Cellar scenery billboard disables shadow casting."): return
        if prop.billboard == BaseMaterial3D.BILLBOARD_FIXED_Y:
            upright_count += 1
        elif not require(prop.billboard == BaseMaterial3D.BILLBOARD_DISABLED, "Floor fitting lies flat without billboarding."): return
        fitting_types[prop.texture.resource_path] = true
    if not require(fitting_types.size() == 32 and upright_count == 70 and redrawn_props.get_child_count() == original_props.get_child_count(),
            "All 32 cellar object types have matching redrawn and classic sprites at each placement."): return
    # Each camera occupies a walkable cell from the English 1.22 map.
    var cameras := [
        ["landing", Vector2(3.5, 2.5), 90.0],
        ["columns", Vector2(9.10, 9.20), 319.4],
        ["well", Vector2(9.4, 8.15), 174.0],
        ["pantry", Vector2(14.55, 10.83), 325.0],
        ["wine-store", Vector2(15.10, 4.12), 37.8],
        ["ladder", Vector2(11.45, 3.45), 4.9],
        ["strongbox", Vector2(4.44, 13.50), 3.4],
        ["hanging-stores", Vector2(3.45, 4.2), 263.0],
        ["stone-head", Vector2(8.5, 16.5), 90.0],
    ]
    for camera in cameras:
        if not require(cellar.RestorePose(camera[1], deg_to_rad(camera[2]), false), "Camera in " + camera[0]): return
        for restored in [false, true]:
            await mode(restored)
            await frames(2)
            if not await save_frame(camera[0] + ("-redrawn" if restored else "-original")): return
        if camera[0] in ["columns", "well", "wine-store"]:
            if not require(redrawn_props.is_visible_in_tree() and not original_props.is_visible_in_tree(), "Recreated 2D sprites are the redrawn default."): return
            var before := view.get_texture().get_image().get_data()
            var pose := eye.global_transform
            key(KEY_V, true)
            await frames(1)
            key(KEY_V, false)
            await frames(2)
            if not require(original_props.is_visible_in_tree() and not redrawn_props.is_visible_in_tree() and cellar.RestoredArtwork, "V switches cellar scenery to classic 2D sprites while keeping redrawn walls."): return
            if not await save_frame(camera[0] + "-classic-scenery"): return
            if not require(before != view.get_texture().get_image().get_data(), "The displayed fitting changes at the same camera."): return
            key(KEY_V, true)
            await frames(1)
            key(KEY_V, false)
            await frames(2)
            if not require(redrawn_props.is_visible_in_tree() and not original_props.is_visible_in_tree() and eye.global_transform == pose and before == view.get_texture().get_image().get_data(),
                    "V restores identical painted pixels and camera pose."): return
    if film:
        DirAccess.make_dir_recursive_absolute(destination.path_join("movie"))
        var frame_number := 0
        for camera in cameras:
            var start: Vector2 = camera[1]
            var angle: float = deg_to_rad(camera[2] - 8.0)
            if not cellar.RestorePose(start, angle, false): tree.quit(1); return
            for i in 60:
                # Render a two-second forward drift and pan through each part of the cellar.
                cellar.Step(Vector2(0, 0.065), 0.068, 1.0 / 30)
                await frames(1)
                await RenderingServer.frame_post_draw
                var frame := view.get_texture().get_image()
                frame.resize(1280, roundi(1280.0 * frame.get_height() / frame.get_width()), Image.INTERPOLATE_LANCZOS)
                if frame.save_jpg(destination.path_join("movie/%04d.jpg" % frame_number), 0.95) != OK: tree.quit(1); return
                frame_number += 1
    window.mode = Window.MODE_WINDOWED
    window.size = Vector2i(800, 600)
    await frames(14)
    if not require(view.size == Vector2i(800, 600), "Resizing to 800 x 600 retains the full 800 x 600 viewport."): return
    print("PASS cellar")
    tree.quit()
