extends Control

const MUNICIPALITY_MANAGER_SCRIPT = preload("res://scripts/municipality/MunicipalityManager.gd")

@onready var start_button: Button = %StartButton
@onready var status_label: Label = %StatusLabel

var municipality_manager: MunicipalityManager


func _ready() -> void:
	municipality_manager = MUNICIPALITY_MANAGER_SCRIPT.new()
	var load_result: Error = municipality_manager.load_municipalities()
	if load_result == OK:
		status_label.text = "自治体データを読み込みました"
	else:
		status_label.text = "自治体データを読み込めませんでした"
	start_button.pressed.connect(_on_start_button_pressed)


func _on_start_button_pressed() -> void:
	status_label.text = "ゲーム開始機能は準備中です"
