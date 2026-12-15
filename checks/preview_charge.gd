extends SceneTree

var spine: Node2D
var shield: Node2D
var camera: Camera2D
var facing := "Right"

func _init() -> void:
    _run.call_deferred()

func _run() -> void:
    var animation := "plow"
    var sample_time := 1.0
    var shield_only := false
    for argument in OS.get_cmdline_user_args():
        if argument.begins_with("--animation="):
            animation = argument.trim_prefix("--animation=")
        elif argument.begins_with("--time="):
            sample_time = float(argument.trim_prefix("--time="))
        elif argument.begins_with("--facing="):
            facing = argument.trim_prefix("--facing=")
        elif argument == "--shield-only":
            shield_only = true
    shield = load("res://CeremonialBeast/scenes/vfx/charge_shield.tscn").instantiate()
    root.add_child(shield)
    shield.scale = Vector2(-0.45 if facing == "Right" else 0.45, 0.45)
    if shield_only:
        shield.position = Vector2(455 if facing == "Right" else 825, 360)
    else:
        if not ClassDB.class_exists("SpineSprite"):
            push_error("SpineSprite extension is not registered")
            quit(2)
            return
        # Populate the texture cache directly, so the preview never needs an editor import.
        var texture_path := "res://animations/monsters/ceremonial_beast/ceremonial_beast.png"
        var atlas_texture := ImageTexture.create_from_image(Image.load_from_file(texture_path))
        atlas_texture.take_over_path(texture_path)
        var atlas_resource = ClassDB.instantiate("SpineAtlasResource")
        var skeleton_resource = ClassDB.instantiate("SpineSkeletonFileResource")
        var atlas_error = atlas_resource.load_from_atlas_file("res://animations/monsters/ceremonial_beast/ceremonial_beast.atlas")
        var skeleton_error = skeleton_resource.load_from_file("res://animations/monsters/ceremonial_beast/ceremonial_beast.skel")
        if atlas_error != OK or skeleton_error != OK:
            push_error("Spine source load failed: atlas=%s skeleton=%s" % [atlas_error, skeleton_error])
            quit(3)
            return
        var data = ClassDB.instantiate("SpineSkeletonDataResource")
        data.set_atlas_res(atlas_resource)
        data.set_skeleton_file_res(skeleton_resource)
        data.set_default_mix(0.05)
        data.update_skeleton_data()
        if not data.is_skeleton_data_loaded():
            push_error("Spine data is not loaded")
            quit(4)
            return
        for clip in data.get_animations():
            print("CLIP ", clip.get_name(), " duration=", clip.get_duration())
        spine = ClassDB.instantiate("SpineSprite")
        spine.set("skeleton_data_res", data)
        spine.scale = shield.scale
        root.add_child(spine)
        root.move_child(spine, 0)
        for attempt in range(300):
            if spine.get_skeleton() != null and spine.get_animation_state() != null:
                break
            await process_frame
        if spine.get_skeleton() == null or data.find_animation(animation) == null:
            push_error("Skeleton or requested animation is missing: " + animation)
            quit(5)
            return
        camera = Camera2D.new()
        root.add_child(camera)
        spine.get_animation_state().set_animation(animation, false, 0)
        process_frame.connect(_follow_bone)
    await create_timer(sample_time).timeout
    _follow_bone()
    if spine != null:
        for bone_name in ["body_front", "shoulders", "head"]:
            print("BONE ", bone_name, " ", spine.get_global_bone_transform(bone_name))
        print("TRACK_TIME ", spine.get_animation_state().get_current(0).get_track_time())
    await RenderingServer.frame_post_draw
    var capture := root.get_texture().get_image()
    var output := ProjectSettings.globalize_path("res://charge-preview.png")
    var result := capture.save_png(output)
    print("CAPTURE_RESULT ", result, " ", output, " size=", capture.get_size())
    if spine != null:
        process_frame.disconnect(_follow_bone)
        spine.free()
        spine = null
    quit(0 if result == OK else 6)

func _follow_bone() -> void:
    if spine == null or camera == null:
        return
    var transform: Transform2D = spine.get_global_bone_transform("body_front")
    shield.global_position = transform.origin
    camera.global_position = transform.origin + Vector2(0, -40)
