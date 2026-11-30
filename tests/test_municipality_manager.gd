extends SceneTree

const MUNICIPALITY_MANAGER_SCRIPT = preload("res://scripts/municipality/MunicipalityManager.gd")


func _initialize() -> void:
	var manager: MunicipalityManager = MUNICIPALITY_MANAGER_SCRIPT.new()
	var load_result: Error = manager.load_municipalities()
	assert(load_result == OK, "The municipality JSON should load.")
	assert(manager.municipalities_by_id.size() == 62, "The municipality list should contain 62 entries.")
	assert(manager.get_municipality("tokyo_chiyoda").name == "千代田区", "Municipality IDs should resolve to their data.")

	var duplicate_result: Error = manager.load_municipalities("res://tests/fixtures/duplicate_municipalities.json")
	assert(duplicate_result == ERR_ALREADY_EXISTS, "Duplicate municipality IDs should be rejected.")
	assert(manager.municipalities_by_id.size() == 62, "A failed load should not replace the current data.")
	print("MunicipalityManager tests passed.")
	quit()
