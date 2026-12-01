class_name TurnManager
extends Node

var current_turn: int = 1


func advance_turn() -> void:
	current_turn += 1
