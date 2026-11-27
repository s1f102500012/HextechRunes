extends SceneTree

# 打包后的自检：把 PCK 挂进一个空工程，对照 assets 目录逐个文件核对运行时的读取方式仍然成立。
# 读取方式与 pack_mod.gd 的打包策略一一对应，改策略时两边一起改。
const PackPolicy := preload("res://pack_mod.gd")


func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 3:
		push_error("Usage: godot --headless --path <tool_project> -s verify_pack.gd -- <assets_dir> <pck> <mod_id>")
		quit(1)
		return

	var assets_root := args[0]
	var mod_id := args[2]
	if not ProjectSettings.load_resource_pack(args[1]):
		push_error("Unable to mount %s" % args[1])
		quit(1)
		return

	var problems: Array[String] = []
	var counts := {}
	_check_tree(assets_root, assets_root, mod_id, problems, counts)
	for key: String in counts.keys():
		print("  verified %-28s %4d" % [key, counts[key]])
	for problem in problems:
		push_error(problem)
	if not problems.is_empty():
		push_error("Pack verification failed: %d problem(s)" % problems.size())
	quit(0 if problems.is_empty() else 1)


func _check_tree(assets_root: String, current_dir: String, mod_id: String, problems: Array[String], counts: Dictionary) -> void:
	var dir := DirAccess.open(current_dir)
	if dir == null:
		problems.append("Unable to open %s" % current_dir)
		return

	for subdir in dir.get_directories():
		_check_tree(assets_root, current_dir.path_join(subdir), mod_id, problems, counts)

	for file_name in dir.get_files():
		var extension := file_name.get_extension().to_lower()
		var relative_path := current_dir.path_join(file_name).trim_prefix(assets_root + "/")
		if file_name.begins_with(".") or relative_path == mod_id + ".json":
			continue

		var res_path := "res://%s/%s" % [mod_id, relative_path]
		var kind := ""
		if extension in PackPolicy.SKIPPED_EXTENSIONS:
			kind = "left out"
			if FileAccess.file_exists(res_path):
				problems.append("%s should not be packed" % res_path)
		elif _is_raw_only(relative_path):
			kind = "raw image" if extension == "png" else "raw file"
			if not FileAccess.file_exists(res_path):
				problems.append("%s is missing" % res_path)
			elif extension == "png" and not _decodes(FileAccess.get_file_as_bytes(res_path)):
				problems.append("%s does not decode as PNG or WebP" % res_path)
			elif extension == "json" and JSON.parse_string(FileAccess.get_file_as_string(res_path)) == null:
				problems.append("%s is not valid JSON" % res_path)
			if ResourceLoader.exists(res_path) and extension == "png":
				problems.append("%s still carries an import remap" % res_path)
		elif extension in PackPolicy.IMPORTED_ONLY_EXTENSIONS:
			kind = "imported only"
			if FileAccess.file_exists(res_path):
				problems.append("%s source should not be packed" % res_path)
			if not ResourceLoader.exists(res_path) or ResourceLoader.load(res_path) == null:
				problems.append("%s does not load through its import" % res_path)
		elif extension == "png" or extension == "jpg" or extension == "jpeg":
			kind = "raw + imported image"
			if not FileAccess.file_exists(res_path):
				problems.append("%s raw file is missing" % res_path)
			if not ResourceLoader.exists(res_path) or not (ResourceLoader.load(res_path) is Texture2D):
				problems.append("%s does not load through its import" % res_path)
		else:
			kind = "plain file"
			if not FileAccess.file_exists(res_path):
				problems.append("%s is missing" % res_path)
		counts[kind] = counts.get(kind, 0) + 1


func _is_raw_only(relative_path: String) -> bool:
	for prefix: String in PackPolicy.RAW_ONLY_PREFIXES:
		if relative_path.begins_with(prefix):
			return true
	return false


func _decodes(bytes: PackedByteArray) -> bool:
	var image := Image.new()
	var is_webp := bytes.size() >= 12 and bytes.slice(0, 4).get_string_from_ascii() == "RIFF" and bytes.slice(8, 12).get_string_from_ascii() == "WEBP"
	return (image.load_webp_from_buffer(bytes) if is_webp else image.load_png_from_buffer(bytes)) == OK
