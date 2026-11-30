class_name GameManager
extends Node

var is_game_active: bool = false


func start_new_game() -> void:
	is_game_active = true


func end_game() -> void:
	is_game_active = false
