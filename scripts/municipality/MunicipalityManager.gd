class_name MunicipalityManager
extends Node

const DATA_FILE_PATH: String = "res://data/municipalities.json"

var municipalities_by_id: Dictionary = {}


func load_municipalities(file_path: String = DATA_FILE_PATH) -> Error:
	if not FileAccess.file_exists(file_path):
		push_error("Municipality data file does not exist: %s" % file_path)
		return ERR_FILE_NOT_FOUND

	var file := FileAccess.open(file_path, FileAccess.READ)
	if file == null:
		push_error("Could not open municipality data file: %s" % file_path)
		return FileAccess.get_open_error()

	var json := JSON.new()
	var parse_result: Error = json.parse(file.get_as_text())
	if parse_result != OK:
		push_error("Invalid municipality JSON: %s" % json.get_error_message())
		return ERR_PARSE_ERROR
	if not (json.data is Array):
		push_error("Municipality JSON root must be an array.")
		return ERR_INVALID_DATA

	var loaded_municipalities: Dictionary = {}
	for entry in json.data:
		if not (entry is Dictionary):
			push_error("Each municipality entry must be an object.")
			return ERR_INVALID_DATA
		var municipality: MunicipalityData = MunicipalityData.from_dictionary(entry)
		if municipality == null:
			push_error("Municipality entries must have non-empty id, name, and category fields.")
			return ERR_INVALID_DATA
		if loaded_municipalities.has(municipality.id):
			push_error("Duplicate municipality ID: %s" % municipality.id)
			return ERR_ALREADY_EXISTS
		loaded_municipalities[municipality.id] = municipality

	municipalities_by_id = loaded_municipalities
	return OK


func get_municipality(municipality_id: String) -> MunicipalityData:
	return municipalities_by_id.get(municipality_id) as MunicipalityData
