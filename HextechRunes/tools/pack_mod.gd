extends SceneTree

# 打包策略（只在带导入工程的模式下生效）：
# - RAW_ONLY_PREFIXES 下的文件只由模组自己读原始字节解码（HextechTextures.LoadUiTexture、选择界面粒子数据），
#   不带 .import 与导入产物；其中的 PNG 原路径换成有损 WebP（运行时按文件头识别），JSON 去掉空白。
# - LOSSLESS_FILES 是被着色器当数据读的贴图（溶解图按颜色通道取阈值、调色板与颜色查找图按坐标取色），保持原 PNG：
#   有损 WebP 不保留完全透明处的颜色，色度还会降采样。清单由测试 PackedEffectDataTexturesStayLossless 对照粒子数据与特效骨架核对。
# - IMPORTED_ONLY_EXTENSIONS 的文件只经 ResourceLoader 读取，运行时用的是导入产物，源文件不进包。
# - 其余文件源文件与导入产物都带：遗物、卡牌等图标既被原版按导入资源读取，也被模组界面按原始图片读取。
const RAW_ONLY_PREFIXES: Array[String] = ["images/effects/"]
const IMPORTED_ONLY_EXTENSIONS: Array[String] = ["wav"]
const SKIPPED_EXTENSIONS: Array[String] = ["md"]
const LOSSLESS_FILES: Array[String] = [
	"images/effects/circle_of_death/augment_bladewaltz_shape7b.png",
	"images/effects/circle_of_death/augment_circleofdeath2_alpha1b.png",
	"images/effects/circle_of_death/augment_circleofdeath_alpha1b.png",
	"images/effects/circle_of_death/augment_circleofdeath_color.png",
	"images/effects/circle_of_death/augment_circleofdeath_color1.png",
	"images/effects/circle_of_death/augment_circleofdeath_color2.png",
	"images/effects/circle_of_death/augment_circleofdeath_trail_alpha1c.png",
	"images/effects/circle_of_death/augment_circleofdeath_trail_alpha9.png",
	"images/effects/divine_intervention/akshan_base_e_erode.png",
	"images/effects/divine_intervention/olaf_skin25_particles_1_558.png",
	"images/effects/kiwi_selection/15.png",
	"images/effects/kiwi_selection/4636_active_disslovel_wisp_tile.png",
	"images/effects/kiwi_selection/defaultcoloroverlifetime.png",
	"images/effects/kiwi_selection/diana_skin47_r_up_cylinder.png",
	"images/effects/kiwi_selection/kiwi_augmentcard_dissolve_01.png",
	"images/effects/kiwi_selection/kogmaw_skin55_diamondtexture_1.png",
	"images/effects/kiwi_selection/samira_base_p_screen_flames_soft.png",
	"images/effects/kiwi_selection/shen_skin49_vertical_mask_z02_01.png",
	"images/effects/light_em_up/base_einstein_01_mult.png",
	"images/effects/light_em_up/base_noisec.png",
	"images/effects/light_em_up/sett_skin19_ba_impacttero.png",
	"images/effects/light_em_up/teemo_skin37_noise.png",
	"images/effects/light_em_up/teemo_skin37_r_erosionshapes01.png",
	"images/effects/magic_missile/hiteffect_gradient_64.png",
	"images/effects/magic_missile/tft8_starguardian_noise08.png",
	"images/effects/mikaels_blessing/global_item_elixirofiron_darkglow.png",
	"images/effects/mikaels_blessing/milio_base_r_ring_erode.png",
	"images/effects/twin_flames/3026_items_einstein_01_mult.png",
	"images/effects/twin_flames/base_noisec.png",
	"images/effects/twin_flames/sett_skin19_ba_impacttero.png",
	"images/effects/twin_flames/teemo_skin37_r_erosionshapes01.png",
	"images/effects/twin_flames/tristana_skin41_noise.png",
]
const LOSSY_WEBP_QUALITY := 0.85
# 小图换编码省不了多少，颜色渐变小图反而最容易被色度降采样弄花。
const LOSSY_MIN_BYTES := 8192
const STAGING_DIR := ".pack_staging"

var _stats := {}


func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 and args.size() != 3:
		push_error("Usage: godot --headless --path <tool_project> -s pack_mod.gd -- <manifest_json> <output_pck> [import_project_root]")
		quit(1)
		return

	var manifest_source := args[0]
	var output_pck := args[1]
	var import_project_root := args[2] if args.size() == 3 else ""
	var asset_root := manifest_source.get_base_dir()
	var manifest_name := manifest_source.get_file()
	var manifest_json := JSON.parse_string(FileAccess.get_file_as_string(manifest_source))
	if typeof(manifest_json) != TYPE_DICTIONARY:
		push_error("manifest json is not a JSON object")
		quit(1)
		return

	var mod_id := String(manifest_json.get("id", ""))
	if mod_id.is_empty():
		push_error("manifest json is missing id")
		quit(1)
		return

	var packer := PCKPacker.new()
	var err := packer.pck_start(output_pck)
	if err != OK:
		push_error("pck_start failed: %s" % err)
		quit(err)
		return

	if import_project_root.is_empty():
		err = _add_asset_tree(packer, asset_root, asset_root, mod_id, manifest_name)
	else:
		err = _add_import_project(packer, import_project_root, mod_id)
	if err != OK:
		quit(err)
		return

	err = packer.flush(true)
	if err != OK:
		push_error("flush failed: %s" % err)
		quit(err)
		return

	print("Created ", output_pck)
	quit()


func _add_asset_tree(packer: PCKPacker, asset_root: String, current_dir: String, mod_id: String, manifest_name: String) -> int:
	var dir := DirAccess.open(current_dir)
	if dir == null:
		push_error("Unable to open asset dir: %s" % current_dir)
		return ERR_CANT_OPEN

	for subdir in dir.get_directories():
		var err := _add_asset_tree(packer, asset_root, current_dir.path_join(subdir), mod_id, manifest_name)
		if err != OK:
			return err

	for file_name in dir.get_files():
		if current_dir == asset_root and file_name == manifest_name:
			continue
		if file_name.begins_with("."):
			continue

		var source_path := current_dir.path_join(file_name)
		var relative_path := source_path.trim_prefix(asset_root + "/")
		var packed_path := "res://%s/%s" % [mod_id, relative_path]
		var err := packer.add_file(packed_path, source_path)
		if err != OK:
			push_error("add_file failed for %s -> %s: %s" % [source_path, packed_path, err])
			return err

	return OK


func _add_import_project(packer: PCKPacker, import_project_root: String, mod_id: String) -> int:
	var mod_root := import_project_root.path_join(mod_id)
	var staging := import_project_root.path_join(STAGING_DIR)
	_remove_tree(staging)

	# 源文件树里的 .import 决定带哪些导入产物；.godot/imported 里没人引用的旧产物不进包。
	var imported := {}
	var err := _add_mod_tree(packer, mod_root, mod_root, "res://%s" % mod_id, staging, imported)
	if err != OK:
		return err

	for res_path: String in imported.keys():
		var source_path := import_project_root.path_join(res_path.trim_prefix("res://"))
		if not FileAccess.file_exists(source_path):
			push_error("imported file is missing, re-run the import: %s" % res_path)
			return ERR_FILE_NOT_FOUND
		err = _add(packer, res_path, source_path, "imported")
		if err != OK:
			return err

	for key: String in _stats.keys():
		print("  %-22s %4d files %8.2f MB" % [key, _stats[key][0], _stats[key][1] / 1048576.0])
	return OK


func _add_mod_tree(packer: PCKPacker, root_dir: String, current_dir: String, packed_prefix: String, staging: String, imported: Dictionary) -> int:
	var dir := DirAccess.open(current_dir)
	if dir == null:
		push_error("Unable to open pack dir: %s" % current_dir)
		return ERR_CANT_OPEN

	for subdir in dir.get_directories():
		var err := _add_mod_tree(packer, root_dir, current_dir.path_join(subdir), packed_prefix, staging, imported)
		if err != OK:
			return err

	for file_name in dir.get_files():
		var extension := file_name.get_extension().to_lower()
		if file_name.begins_with(".") or extension in SKIPPED_EXTENSIONS:
			continue

		var source_path := current_dir.path_join(file_name)
		var relative_path := source_path.trim_prefix(root_dir + "/")
		var pack_source := source_path
		var kind := "source"
		if extension == "import":
			if _is_raw_only(relative_path.trim_suffix(".import")):
				_count("dropped import", source_path)
				continue
			for dest: String in _import_dest_files(source_path):
				imported[dest] = true
			kind = "import remap"
		elif extension in IMPORTED_ONLY_EXTENSIONS and FileAccess.file_exists(source_path + ".import"):
			_count("dropped source", source_path)
			continue
		elif _is_raw_only(relative_path):
			pack_source = _stage_compact(source_path, relative_path, extension, staging)
			kind = "raw (compacted)" if pack_source != source_path else "raw"

		var err := _add(packer, packed_prefix.path_join(relative_path), pack_source, kind)
		if err != OK:
			return err

	return OK


func _add(packer: PCKPacker, packed_path: String, source_path: String, kind: String) -> int:
	var err := packer.add_file(packed_path, source_path)
	if err != OK:
		push_error("add_file failed for %s -> %s: %s" % [source_path, packed_path, err])
		return err
	_count(kind, source_path)
	return OK


func _count(kind: String, path: String) -> void:
	var entry: Array = _stats.get(kind, [0, 0])
	entry[0] += 1
	entry[1] += FileAccess.get_file_as_bytes(path).size()
	_stats[kind] = entry


func _is_raw_only(relative_path: String) -> bool:
	for prefix: String in RAW_ONLY_PREFIXES:
		if relative_path.begins_with(prefix):
			return true
	return false


func _import_dest_files(import_path: String) -> Array:
	var config := ConfigFile.new()
	if config.load(import_path) != OK:
		push_error("Unable to read import file: %s" % import_path)
		return []
	return config.get_value("deps", "dest_files", [])


# 压缩一个只由模组自己解码的文件，返回进包用的文件路径；没有更小的写法时返回原路径。
func _stage_compact(source_path: String, relative_path: String, extension: String, staging: String) -> String:
	var original := FileAccess.get_file_as_bytes(source_path)
	var compact := PackedByteArray()
	if extension == "png":
		if original.size() >= LOSSY_MIN_BYTES and not (relative_path in LOSSLESS_FILES):
			compact = _lossy_webp(original)
	elif extension == "json":
		compact = _strip_json_whitespace(original.get_string_from_utf8()).to_utf8_buffer()
	if compact.is_empty() or compact.size() >= original.size():
		return source_path

	var staged_path := staging.path_join(relative_path)
	DirAccess.make_dir_recursive_absolute(staged_path.get_base_dir())
	var file := FileAccess.open(staged_path, FileAccess.WRITE)
	if file == null:
		push_error("Unable to write staged file: %s" % staged_path)
		return source_path
	file.store_buffer(compact)
	file.close()
	return staged_path


# PNG 转有损 WebP（透明通道无损）。
func _lossy_webp(png: PackedByteArray) -> PackedByteArray:
	var image := Image.new()
	if image.load_png_from_buffer(png) != OK:
		return PackedByteArray()
	return image.save_webp_to_buffer(true, LOSSY_WEBP_QUALITY)


# 去掉 JSON 里字符串之外的空白；不解析也不重排，数值的写法原样保留。
func _strip_json_whitespace(text: String) -> String:
	var out := PackedStringArray()
	var start := 0
	var in_string := false
	var index := 0
	var length := text.length()
	while index < length:
		var character := text[index]
		if in_string:
			if character == "\\":
				index += 1
			elif character == "\"":
				in_string = false
		elif character == "\"":
			in_string = true
		elif character == " " or character == "\n" or character == "\t" or character == "\r":
			out.append(text.substr(start, index - start))
			start = index + 1
		index += 1
	out.append(text.substr(start))
	return "".join(out)


func _remove_tree(path: String) -> void:
	var dir := DirAccess.open(path)
	if dir == null:
		return
	for subdir in dir.get_directories():
		_remove_tree(path.path_join(subdir))
	for file_name in dir.get_files():
		dir.remove(file_name)
	DirAccess.remove_absolute(path)
