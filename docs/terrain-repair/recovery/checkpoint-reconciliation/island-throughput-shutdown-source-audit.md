{
  "schema": "terrain-throughput-exit-source-audit-v1",
  "kind": "read_only_source_review",
  "repository": "Hi62384/predator-isle",
  "source_commit": "d222ebe6b6aa3db531c5f249e13c26a6a14044e6",
  "observed_run": {
    "attribution": "Exact native receipt facts supplied by parent; no CI polling, artifact or job-log retrieval in this audit.",
    "run_prefix": "467544",
    "label": "C3",
    "pid": 3719,
    "native_exit": 0,
    "strict_accepted": false,
    "sole_runtime_error": "WARNING: ObjectDB instances leaked at exit.",
    "runtime_error_lines": 1,
    "joined": true,
    "drained": true,
    "unchanged_input_count": 1362,
    "sampled_peak_private_bytes": 1312169984,
    "elapsed_seconds": 21.536,
    "deadline_seconds": 180,
    "memory_limit_mib": 2048,
    "role_boundary": "Parent verified d222 -> b2d0 changes only TerrainIslands; both measured roles use the original ownership implementations."
  },
  "sources": {
    "throughput_fixture": {
      "path": "tools/csharp/TerrainThroughputCheck.cs",
      "blob": "27650dd49a7ab9e991527f20a37db1a9b50609fa"
    },
    "host": {
      "path": "scripts/csharp/terrain/ChunkTerrain.cs",
      "blob": "e34c89287eb8af6e80eb556df91d683cd3f5c7ff"
    },
    "upload_pool": {
      "path": "scripts/csharp/terrain/ChunkTerrainUploads.cs",
      "blob": "39d856e81aa53d59560c7e753b3740c096ed044e"
    },
    "host_rings": {
      "path": "scripts/csharp/terrain/ChunkTerrainRings.cs",
      "blob": "ef9898fd15e0ad5f7fb11326efaead9c0b23062b"
    },
    "terminal_holders": {
      "path": "scripts/csharp/terrain/ChunkTerrainLifetime.cs",
      "blob": "1e719352f8f829546845e7dba130c1b9df509819"
    },
    "cave_shutdown": {
      "path": "scripts/csharp/caves/CaveStreamer.cs",
      "blob": "419938e9921ae685fa4b5a46c6756f45f7ed9f5b"
    },
    "ring_shutdown": {
      "path": "scripts/csharp/terrain/TerrainRingStream.cs",
      "blob": "e68b6f8e1c540bc82eaf3c862d9004838ff5c142"
    },
    "builder": {
      "path": "scripts/csharp/terrain/TerrainMeshBuilder.cs",
      "blob": "6f33d449e1531d20fccf8af4ce5e961b89e05170"
    },
    "old_saved_owner": "934f9f14d8a3c8be6af80552319fe802b7d2c3b4",
    "old_per_owner_scope": "27a80b1798a5501fd0ff0377cf81a1bbe972e1f7",
    "published_saved_owner_fix": "bfd0c3c0a0cb8d5630b89ca960464ecec5be6250",
    "published_per_owner_scope_fix": "b84b7c2805f31928df8fc94bb04ac05712434fee",
    "published_fix_checks": "e2ee4f6df2bb28a66cdf5eaaf4f4934e7af6cb91",
    "independent_published_fix_review_blob": "24803eda6f0b378b7f893ee9a7a46f66c3e4a3c8"
  },
  "findings": [
    {
      "id": "scene_ownership",
      "status": "source_confirmed",
      "where": "TerrainThroughputCheck._Ready and completion",
      "detail": "The fixture instantiates scenes/main.tscn, attaches it with AddChild(world), and eventually requests SceneTree.Quit. It does not detach the world or call an alternate stop path. Absence of an explicit fixture world.Free is not proof that scene-tree-owned nodes are stranded."
    },
    {
      "id": "pool_ownership",
      "status": "source_confirmed",
      "where": "ChunkTerrainUploads._stage_chunk and _release_node",
      "detail": "New pooled mesh nodes are attached with AddChild. Release clears their mesh/child mesh/material references, retains up to 128 still-parented nodes, and QueueFree handles excess. These methods do not RemoveChild. Clearing _chunk_pool in _ExitTree therefore does not itself orphan a detached pool."
    },
    {
      "id": "join_release_boundary",
      "status": "source_confirmed",
      "where": "ChunkTerrain._ExitTree; CaveStreamer.shutdown; TerrainRingStream.Dispose",
      "detail": "The host shuts down GPU waits, stops cave workers and transactions, disposes the ring stream after its task/native-preparation joins, joins legacy workers, then clears caches and releases configured sampler, configuration scope, and generated/flight holders. Cave shutdown releases owned transaction and completed-product holders after joined work. No omitted worker join or new detached-node lifetime defect was found in these reviewed paths.",
      "limit": "This is source ordering, not an independent observation that every listed branch executed in C3."
    },
    {
      "id": "known_fix_reachable",
      "status": "source_confirmed",
      "detail": "ChunkTerrain constructor defaults enter TerrainSavedConfiguration.Load and the original saved HeldGraph. _configure_noise invokes RetainCurrentConfiguration before and after the private snapshot is established. TerrainMeshBuilder._configure_noise also creates and retains a TerrainResourceScope for each configured builder; builder Dispose releases it after joins. Thus both original owning-temporary defects are on this exact actual-world path, not solely test-only helpers."
    },
    {
      "id": "known_fix_scope",
      "status": "confirmed_prior_native_defect_plus_source_reachability",
      "detail": "The original HeldGraph native.Add(resource) leaves an implicit owning Variant temporary; the prior isolated actual private HeldGraph probe observed 1 -> 3 -> 2 with unchanged GC counters. Original TerrainResourceScope additionally leaves private property/collection/object views unscoped. The bfd0/b84b changes dispose those private references once, preserving graph traversal/order/contents and the final holder-release boundary without disposing borrowed Resources.",
      "inference": "Removing these references can remove resources held beyond the intended owner lifetime. It is a plausible covered path for an exit-time ObjectDB warning, but no leaked class/instance or holder from C3 has been identified."
    },
    {
      "id": "fixture_views",
      "status": "source_confirmed_with_limited_interpretation",
      "detail": "The unchanged fixture retains its own loadingProgress/latency report containers and creates unscoped progress/result/row/Variant views. The inspected TerrainRingStream publication-latency payload contains only key/source/generation/timing/bool values, not meshes, shapes or Resource handles. These value-only containers alone do not identify an ObjectDB Resource leak. The PackedScene load and duplicated ring settings also use normal managed Resource lifetimes; this review does not establish that either leaked or authorize disposing shared loaded Resources."
    }
  ],
  "conclusion": {
    "concrete_new_missing_world_cleanup_found": false,
    "confirmed_old_temporary_ownership_defect_reached": true,
    "published_fix_covers_a_plausible_path": true,
    "c3_leak_cause_identified": false,
    "island_hoist_causality_established": false,
    "old_native134_or139_cause_established": false,
    "no_warning_waiver": true,
    "current_cohort_remains_rejected": true,
    "future_boundary": "Any subsequent cohort using ownership-corrected runtime must declare that common source change for both roles and preserve the original warning-bearing cohort. It cannot retroactively validate C3 or demonstrate a crash cure."
  },
  "actions": {
    "source_edits": false,
    "new_fixtures": false,
    "builds": false,
    "engines": false,
    "ci_or_ref_writes": false,
    "ci_downloads": false
  },
  "limits": [
    "ObjectDB warning supplies no leaked type/ID/count beyond one matching runtime-error line.",
    "No heap/native stack or per-holder C3 evidence was recovered in this source audit.",
    "The whole repository and every temporary native view were not re-audited; no global leak-free claim."
  ]
}
