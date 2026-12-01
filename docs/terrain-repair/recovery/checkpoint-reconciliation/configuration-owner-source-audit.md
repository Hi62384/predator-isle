{
  "schema": "predator-isle/configuration-ownership-independent-source-review/v1",
  "reviewed_commit": "dcc1a766bb1b5d8a1c4ea173142cb38d3421c132",
  "comparison_base": "d615d285",
  "scope": "Read-only source reconciliation; no builds, native processes, CI/ref actions or artifact retrieval.",
  "conclusion": "No concrete runtime or fixture ownership blocker found. Preserve the published fix; do not replace it with the independent inert proposal.",
  "source_pins": [
    {
      "path": "scripts/csharp/terrain/TerrainSavedConfigurationOwner.cs",
      "before": "934f9f14d8a3c8be6af80552319fe802b7d2c3b4",
      "after": "bfd0c3c0a0cb8d5630b89ca960464ecec5be6250"
    },
    {
      "path": "scripts/csharp/terrain/TerrainResourceScope.cs",
      "before": "27a80b1798a5501fd0ff0377cf81a1bbe972e1f7",
      "after": "b84b7c2805f31928df8fc94bb04ac05712434fee"
    },
    {
      "path": "tools/csharp/TerrainSavedConfigurationOwnerChecks.cs",
      "before": "62278994fa5d02905b2ad0af6e2cab6cfc1a7dba",
      "after": "e2ee4f6df2bb28a66cdf5eaaf4f4934e7af6cb91"
    }
  ],
  "independent_proposal": {
    "blob": "f4b914cc43b34936b84cfec1982cbadc4a1cd674",
    "status": "Unapplied inert saved-owner-only proposal; published implementation covers the same owning sites using indexed helpers and reusable key Variants and also corrects TerrainResourceScope."
  },
  "verified_source_properties": {
    "owner_outer_prefix_same": true,
    "owner_dispose_tail_same": true,
    "scope_dispose_tail_same": true,
    "original_checks_exact_after_removing_additions": true,
    "dictionary_keys_traversal_absent": true,
    "new_forced_gc_calls": false,
    "existing_fixture_blob": "2bea4d19478a59ef32817761830d8e7feb1af791",
    "source_pins": {
      "owner": "bfd0c3c0a0cb8d5630b89ca960464ecec5be6250",
      "scope": "b84b7c2805f31928df8fc94bb04ac05712434fee",
      "checks": "e2ee4f6df2bb28a66cdf5eaaf4f4934e7af6cb91"
    }
  },
  "ownership": "Array.Add copies the scoped object Variant. Property-list elements, dictionary lookup keys/results, StringName arguments and nested item Variants are private owning values. Converted arrays/dictionaries are scoped private views. Visit/RetainValue receive borrowed Variant parameters; neither disposes that parameter. Borrowed Resource leaves and source containers are never disposed.",
  "preserved_semantics": [
    "Saved-holder native-resource early return and Storage/ResourceNotPersistent/script filters.",
    "Scope's original Storage/script rules, including its broader native-resource traversal.",
    "Dictionary values only, depth>16 check and recursion increments, first-seen resource deduplication and traversal order.",
    "Saved Acquire/Refresh/constructor prefix and complete Dispose tail byte-identical; Scope Dispose tail byte-identical.",
    "Removing only the new helper/call/evidence field restores original owner checks622789 byte-for-byte, including all four intentional GC intervals."
  ],
  "regression": {
    "cases": 8,
    "existing_graph_fixture": "2bea4d19478a59ef32817761830d8e7feb1af791",
    "shape": "Each holder: one fresh native leaf and three repetitions of the same exported nested graph; direct Resource plus dictionary-in-array and array-in-dictionary with aliases.",
    "assertions": "During each immediate interval: unchanged GC counters, exact unique Count, exactly+1 native reference per distinct graph Resource, exact return to pre-retain counts with all resources valid, and unchanged counts after repeated Dispose.",
    "cleanup": "Fixture construction Variants are scoped; private nested containers are cleared/disposed after measured holders release. Fresh Resource wrappers remain held through all measured reads.",
    "original_failure_behavior": "The new checks throw ordinary assertions on original runtime; no shared-fixture quiet baseline execution is claimed. Prior original native-leaf1→3→2 evidence remains independent."
  },
  "execution_limit": "The commit documentation reports successful run46753393732/job143022282392 and six strict modes. This source review did not independently download their complete receipts or validate the archive; root owns that verification.",
  "attribution_limit": "The measured native-leaf deferred reference is addressed. Neither this source review nor finite clean processes establish the initial saved texture's third-reference identity, old Array/Dictionary finalizer crash cause, Windows embedded F5, full-world memory stability, or simultaneous generation/frame improvement."
}
