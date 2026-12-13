extends SceneTree
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var main = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate()
	root.add_child(main)
	for frame in 5: await process_frame
	while main.jobs.busy or not main.jobs.queue.is_empty(): await process_frame
	main._benchmark_dialog()
	var cancelled = main.get_child(main.get_child_count() - 1)
	cancelled.canceled.emit()
	assert(main.benchmark_pid == -1)
	await process_frame
	main._benchmark_dialog()
	var first = main.get_child(main.get_child_count() - 1)
	main._benchmark_dialog()
	var second = main.get_child(main.get_child_count() - 1)
	assert(first == second)
	first.confirmed.emit()
	var pid: int = main.benchmark_pid
	assert(pid > 0)
	second.confirmed.emit()
	assert(main.benchmark_pid == pid)
	var started = Time.get_ticks_msec()
	while main.benchmark_pid > 0 and Time.get_ticks_msec() - started < 120000:
		await create_timer(0.1).timeout
	assert(main.benchmark_pid == -1)
	assert(FileAccess.file_exists(main.benchmark_report_path))
	var report = JSON.parse_string(FileAccess.get_file_as_string(main.benchmark_report_path))
	var expected_samples = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBenchmark.gd").SAMPLES
	assert(report.summary.errors == 0 and report.missing.is_empty())
	assert(report.summary.cases == expected_samples.size() * report.seeds.size())
	assert(report.summary.unique_generated == expected_samples.size())
	assert(not main.current_result.is_empty())
	DirAccess.remove_absolute(main.benchmark_report_path)
	main.queue_free()
	await process_frame
	print("UI_BENCHMARK_CHECKS_PASSED cancel, duplicate-confirmation, actual subprocess, report, retained-preview")
	quit()
