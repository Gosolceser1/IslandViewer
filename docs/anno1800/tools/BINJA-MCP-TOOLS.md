# Binary Ninja MCP tool inventory

Game: 1800        Topic: tools
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

Read from the running server (`tools/list`), not from the docs. Total: 75 tools.

`?` marks an optional input; unmarked inputs are required.

| tool | inputs | description |
|---|---|---|
| `bn_analysis_abort` |  | Abort active analysis work for the active binary view. |
| `bn_analysis_status` |  | Return analysis state and progress for the active binary view. |
| `bn_analysis_update` |  | Start an asynchronous analysis update for the active binary view. |
| `bn_analysis_update_and_wait` |  | Run analysis update for the active binary view and wait for completion. |
| `bn_binary_view_get_active` |  | Return the active analyzed Binary Ninja binary view, if any. |
| `bn_binary_view_info` |  | Return metadata for the active analyzed Binary Ninja binary view. |
| `bn_binary_view_list` | ?offset:integer, ?limit:integer | List created binary views and valid uncreated binary view candidates for open file and database items. |
| `bn_binary_view_set_active` | binaryView:string | Activate a binary view by handle, creating the view first if it is available but not yet created. |
| `bn_binary_view_triage` |  | Return a compact read-only summary of the active binary view. |
| `bn_calling_convention_list` | function:string, ?arch:string | List calling conventions available to a function. |
| `bn_calling_convention_set` | function:string, ?arch:string, callingConvention:string | Set a function user calling convention. |
| `bn_comment_delete` | comment:string | Delete the active binary view address comment. |
| `bn_comment_get` | comment:string | Return the active binary view address comment. |
| `bn_comment_set` | comment:string, text:string | Set the active binary view address comment. |
| `bn_data_at` | address:string | Return analysis metadata at an active binary view address. |
| `bn_data_variable_define` | datavar:string, ?definition:string, ?source:string, ?type:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Define a user data variable at an active binary view address. |
| `bn_data_variable_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string | List data variables in the active binary view. |
| `bn_data_variable_undefine` | datavar:string | Undefine a user data variable at an active binary view address. |
| `bn_data_xrefs_from` | address:string, ?length:integer|string, ?offset:integer, ?limit:integer | List data references out of an active binary view address or range. |
| `bn_data_xrefs_to` | address:string, ?length:integer|string, ?offset:integer, ?limit:integer | List data references into an active binary view address or range. |
| `bn_entry_point_list` | ?offset:integer, ?limit:integer | List entry point functions for the active binary view. |
| `bn_export_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string, ?query:string | List export symbols in the active binary view. |
| `bn_function_basic_blocks` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List basic blocks and control-flow edges for one active binary view function. |
| `bn_function_callees` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List callees reached from callsites in one active binary view function. |
| `bn_function_callers` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List callsites that call one active binary view function. |
| `bn_function_complexity` | function:string, ?arch:string | Return derived complexity metrics for one active binary view function. |
| `bn_function_decompile` | function:string, ?arch:string, ?offset:integer, ?limit:integer | Render Pseudo C decompiler text for one active binary view function. |
| `bn_function_disassembly` | function:string, ?arch:string, ?offset:integer, ?limit:integer | Render disassembly text for one active binary view function. |
| `bn_function_il` | function:string, ?arch:string, ?level:string, ?ssa:boolean, ?form:string, ?offset:integer, ?limit:integer | Render text IL for one active binary view function. |
| `bn_function_info` | function:string, ?arch:string | Return a lightweight summary for one active binary view function. |
| `bn_function_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string, ?query:string | List functions in the active binary view. |
| `bn_function_prototype_get` | function:string, ?arch:string | Return a function prototype. |
| `bn_function_prototype_set` | function:string, ?arch:string, prototype:string | Set a function user prototype. |
| `bn_function_search` | query:string, ?offset:integer, ?limit:integer | Search function symbol short, full, and raw names by case-insensitive substring in the active binary view. |
| `bn_function_stack_layout` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List stack variables for one active binary view function. |
| `bn_function_xrefs_from` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List non-call-specific code references out of one active binary view function. |
| `bn_function_xrefs_to` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List non-call-specific code references into one active binary view function. |
| `bn_import_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string, ?query:string | List import symbols in the active binary view. |
| `bn_memory_read` | address:string, length:integer|string | Read bytes from the active binary view without modifying it. |
| `bn_open_item_close` | openItem:string, ?save:string | Close an open Binary Ninja item by handle. |
| `bn_open_item_list` | ?offset:integer, ?limit:integer | List files, databases, and projects currently known to Binary Ninja. |
| `bn_open_item_open` | path:string, ?kind:string, ?setActive:boolean | Open a file, database, or project path in Binary Ninja. |
| `bn_open_item_save` | openItem:string | Save an open Binary Ninja file or database item by handle. |
| `bn_project_file_list` | project:string, ?offset:integer, ?limit:integer | List files contained in an open Binary Ninja project. |
| `bn_project_file_open` | project:string, ?projectFile:string, ?pathInProject:string, ?setActive:boolean | Open a file from an open Binary Ninja project. |
| `bn_relocation_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string | List relocations in the active binary view. |
| `bn_section_create` | section:string, start:string, length:integer|string, ?semantics:string, ?typeName:string, ?alignment:integer|string, ?entrySize:integer|string, ?linkedSection:string, ?infoSection:string, ?infoData:integer|string, ?skipAnalysisUpdate:boolean | Create a persistent user-defined section in mapped memory. |
| `bn_section_delete` | section:string, ?skipAnalysisUpdate:boolean | Delete an existing user-defined section. |
| `bn_section_list` | ?offset:integer, ?limit:integer | List sections in the active binary view. |
| `bn_section_modify` | section:string, ?newSection:string, ?start:string, ?length:integer|string, ?semantics:string, ?typeName:string, ?alignment:integer|string, ?entrySize:integer|string, ?linkedSection:string, ?infoSection:string, ?infoData:integer|string, ?skipAnalysisUpdate:boolean | Modify an existing user-defined section. |
| `bn_segment_list` | ?offset:integer, ?limit:integer | List memory segments in the active binary view. |
| `bn_string_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string, ?query:string, ?previewBytes:integer | List strings in the active binary view. |
| `bn_symbol_define` | symbol:string, name:string, ?type:string, ?binding:string, ?namespace:string, ?ordinal:integer | Define a user symbol at an active binary view address. |
| `bn_symbol_list` | ?offset:integer, ?limit:integer, ?address:string, ?start:string, ?end:string, ?length:integer|string, ?query:string | List symbols in the active binary view. |
| `bn_symbol_list_at` | address:string | List symbols exactly at an active binary view address. |
| `bn_symbol_rename` | symbol:string, ?name:string, newName:string, ?type:string, ?namespace:string, ?ordinal:integer | Define a renamed user symbol for a selected symbol. |
| `bn_symbol_undefine` | symbol:string, ?name:string, ?type:string, ?namespace:string, ?ordinal:integer | Undefine a selected user symbol. |
| `bn_type_define` | source:string, ?types:array, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Parse C source and define selected parsed user types, or all parsed types if none are selected. |
| `bn_type_delete` | type:string | Delete a user type. |
| `bn_type_enum_create` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Create an enum type from C source. |
| `bn_type_enum_modify` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Modify an enum type from C source. |
| `bn_type_info` | type:string | Return active binary view type information. |
| `bn_type_list` | ?offset:integer, ?limit:integer, ?query:string | List active binary view types. |
| `bn_type_parse` | source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Parse C source into types. |
| `bn_type_rename` | type:string, newType:string | Rename a type. |
| `bn_type_search` | query:string, ?offset:integer, ?limit:integer | Search active binary view types by case-insensitive substring. |
| `bn_type_struct_create` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Create a struct type from C source. |
| `bn_type_struct_modify` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Modify a struct type from C source. |
| `bn_type_union_create` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Create a union type from C source. |
| `bn_type_union_modify` | ?type:string, source:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean | Modify a union type from C source. |
| `bn_type_xrefs_from` | type:string, ?recursive:boolean | List outgoing type references from a named type. |
| `bn_type_xrefs_to` | type:string, ?maxItems:integer | List code, data, and type references to a named type. |
| `bn_variable_list` | function:string, ?arch:string, ?offset:integer, ?limit:integer | List variables for one active binary view function. |
| `bn_variable_rename` | function:string, ?arch:string, variable:string, newName:string, ?skipAnalysisUpdate:boolean | Rename a function variable. |
| `bn_variable_set_type` | function:string, ?arch:string, variable:string, ?definition:string, ?source:string, ?type:string, ?options:array, ?includeDirs:array, ?importDependencies:boolean, ?skipAnalysisUpdate:boolean | Set a function variable type. |
