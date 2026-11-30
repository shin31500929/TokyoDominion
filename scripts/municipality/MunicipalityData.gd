class_name MunicipalityData
extends RefCounted

var id: String
var name: String
var category: String
var population: int = 0
var economy: float = 0.0
var industry: float = 0.0
var finances: float = 0.0
var infrastructure: float = 0.0
var public_safety: float = 0.0
var military: float = 0.0
var diplomacy: float = 0.0
var political_stability: float = 0.0


static func from_dictionary(data: Dictionary) -> MunicipalityData:
	var municipality_id: Variant = data.get("id", "")
	var municipality_name: Variant = data.get("name", "")
	var municipality_category: Variant = data.get("category", "")
	if not (municipality_id is String) or municipality_id.is_empty():
		return null
	if not (municipality_name is String) or municipality_name.is_empty():
		return null
	if not (municipality_category is String) or municipality_category.is_empty():
		return null

	var municipality := MunicipalityData.new()
	municipality.id = municipality_id
	municipality.name = municipality_name
	municipality.category = municipality_category
	return municipality
