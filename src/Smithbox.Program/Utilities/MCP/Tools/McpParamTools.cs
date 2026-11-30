using Andre.Formats;
using ModelContextProtocol.Server;
using StudioCore.Editors.Common;
using StudioCore.Editors.ParamEditor;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static StudioCore.Utilities.MCP.McpTools;

namespace StudioCore.Utilities.MCP.Tools;

/// <summary>
/// MCP tools for the Param Editor. Reads go straight to the primary bank; edits are EditorActions on the Param
/// Editor's ActionManager (the same actions as a UI edit), so they can be undone and mark the params modified.
/// </summary>
[McpServerToolType]
public static class McpParamTools
{
    private const int MaxRowsPerCall = 500;

    private static readonly PropertyInfo CellValueProperty = typeof(Param.Cell).GetProperty("Value");

    #region Read
    [McpServerTool(Name = "list_params", Title = "List params", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the project's params: name, row count and whether it has unsaved changes.")]
    public static Task<string> ListParams(
        [Description("Optional: only params whose name contains this text.")] string filter = null,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var bank = Bank(editor);

            var list = bank.Params
                .Where(p => string.IsNullOrWhiteSpace(filter) || p.Key.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Key)
                .Select(p => new { name = p.Key, rows = p.Value.Rows.Count, modified = bank.IsParamDirty(p.Key) })
                .ToList();

            return ToJson(new { count = list.Count, @params = list });
        }, cancellationToken);
    }

    [McpServerTool(Name = "describe_param", Title = "Describe a param", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("The fields of a param: internal name (used by the other tools), display name, type, description, " +
                 "enum values, and which params or text the field refers to. Call before reading or editing a param.")]
    public static Task<string> DescribeParam(
        [Description("Param name, e.g. EquipParamWeapon.")] string param,
        [Description("Optional: only fields whose internal or display name contains this text.")] string fieldFilter = null,
        [Description("Include the full value list of enum fields (can be long). Default false: only the enum's name.")] bool includeEnumValues = false,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var p = RequireParam(Bank(editor), param);
            var meta = GetParamMeta(editor, p);

            var fields = new List<object>();

            foreach (var col in p.Columns)
            {
                var def = col.Def;
                var fm = GetFieldMeta(editor, meta, def);
                var displayName = !string.IsNullOrWhiteSpace(fm?.AltName) ? fm.AltName : def.DisplayName;

                if (!string.IsNullOrWhiteSpace(fieldFilter)
                    && !def.InternalName.Contains(fieldFilter.Trim(), StringComparison.OrdinalIgnoreCase)
                    && !(displayName?.Contains(fieldFilter.Trim(), StringComparison.OrdinalIgnoreCase) ?? false))
                    continue;

                fields.Add(new
                {
                    name = def.InternalName,
                    displayName = displayName != def.InternalName ? displayName : null,
                    type = def.DisplayType.ToString(),
                    bits = def.BitSize > 0 ? def.BitSize : (int?)null,
                    arrayLength = def.ArrayLength > 1 ? def.ArrayLength : (int?)null,
                    description = !string.IsNullOrWhiteSpace(fm?.Wiki) ? fm.Wiki.Trim() : NullIfEmpty(def.Description),
                    @default = def.Default != null ? FormatValue(def.Default) : null,
                    min = def.Minimum != null ? FormatValue(def.Minimum) : null,
                    max = def.Maximum != null ? FormatValue(def.Maximum) : null,
                    isBool = fm?.IsBool == true ? true : (bool?)null,
                    @enum = fm?.EnumType?.Name,
                    enumValues = includeEnumValues && fm?.EnumType?.Values != null ? fm.EnumType.Values : null,
                    paramRefs = fm?.RefTypes?.Count > 0 ? fm.RefTypes.Select(RefText).ToList() : null,
                    textRefs = fm?.FmgRef?.Count > 0 ? fm.FmgRef.Select(f => f.fmg).ToList() : null
                });
            }

            return ToJson(new
            {
                param = p.ParamType,
                paramName = RequireParamName(Bank(editor), p),
                rows = p.Rows.Count,
                fieldCount = fields.Count,
                fields
            });
        }, cancellationToken);
    }

    [McpServerTool(Name = "list_rows", Title = "List param rows", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists row IDs and names of a param, in order, a page at a time.")]
    public static Task<string> ListRows(
        [Description("Param name.")] string param,
        [Description("Optional: only rows whose name contains this text.")] string nameFilter = null,
        [Description("Rows to skip (for paging). Default 0.")] int offset = 0,
        [Description("Rows to return, at most 500. Default 100.")] int limit = 100,
        [Description("Optional: bank name ('primary', 'vanilla', or an aux bank name from list_param_banks). Default 'primary'.")] string bank = null,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var resolvedBank = ResolveBank(editor, bank);
            var p = RequireParam(resolvedBank, param);

            var rows = p.Rows.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(nameFilter))
                rows = rows.Where(r => r.Name != null && r.Name.Contains(nameFilter.Trim(), StringComparison.OrdinalIgnoreCase));

            var matched = rows.ToList();
            var page = matched.Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, MaxRowsPerCall))
                .Select(r => new { id = r.ID, name = NullIfEmpty(r.Name) })
                .ToList();

            return ToJson(new { param = p.ParamType, total = matched.Count, offset = Math.Max(0, offset), rows = page });
        }, cancellationToken);
    }

    [McpServerTool(Name = "find_rows", Title = "Search param rows", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Finds rows with the Param Editor's row search, e.g. 'prop wepType 1', 'proprange weight 5 100', 'name Dagger', " +
                 "'id 1000', 'modified', or several joined with && ('proprange weight 5 100 && name Sword'). get_mass_edit_help lists every " +
                 "row search command. Returns IDs and names; use get_row for the values.")]
    public static Task<string> FindRows(
        [Description("Param name.")] string param,
        [Description("Row search, as typed in the Param Editor's row search box.")] string query,
        [Description("Rows to return, at most 500. Default 100.")] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var bank = Bank(editor);
            var p = RequireParam(bank, param);
            var view = editor.ViewHandler.ActiveView;

            List<Param.Row> found;

            try
            {
                found = view.MassEdit.RSE.Search((bank, p), query ?? "", false, false);
            }
            catch (Exception e)
            {
                throw Error($"The row search '{query}' could not be run: {e.Message}");
            }

            var page = found.Take(Math.Clamp(limit, 1, MaxRowsPerCall))
                .Select(r => new { id = r.ID, name = NullIfEmpty(r.Name) })
                .ToList();

            return ToJson(new { param = p.ParamType, total = found.Count, rows = page });
        }, cancellationToken);
    }

    [McpServerTool(Name = "get_row", Title = "Get a param row", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("The field values of a row. Enum fields also give the value's name.")]
    public static Task<string> GetRow(
        [Description("Param name.")] string param,
        [Description("Row ID.")] int id,
        [Description("Optional: only these fields (internal names).")] string[] fields = null,
        [Description("Include fields at their default value (0, empty). Default true.")] bool includeDefaults = true,
        [Description("When several rows share the ID: which one (0 = first). Default 0.")] int occurrence = 0,
        [Description("Optional: bank name ('primary', 'vanilla', or an aux bank name from list_param_banks). Default 'primary'.")] string bank = null,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var resolvedBank = ResolveBank(editor, bank);
            var p = RequireParam(resolvedBank, param);
            var row = RequireRow(p, id, occurrence);
            var meta = GetParamMeta(editor, p);

            IEnumerable<Param.Column> columns = p.Columns;
            if (fields != null && fields.Length > 0)
                columns = fields.Select(f => RequireColumn(editor, p, f));

            var values = new List<object>();

            foreach (var col in columns)
            {
                var value = row[col].Value;

                if (!includeDefaults && IsDefault(value))
                    continue;

                var fm = GetFieldMeta(editor, meta, col.Def);
                values.Add(new { name = col.Def.InternalName, value = FormatValue(value), enumName = EnumName(fm, value) });
            }

            return ToJson(new { param = p.ParamType, id = row.ID, name = NullIfEmpty(row.Name), fields = values });
        }, cancellationToken);
    }

    [McpServerTool(Name = "get_mass_edit_help", Title = "Mass edit syntax", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("The mass edit syntax and every search, operation and argument command, as this Smithbox version " +
                 "supports them. Read before using run_mass_edit or find_rows.")]
    public static Task<string> GetMassEditHelp(CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var me = editor.ViewHandler.ActiveView.MassEdit;

            var sb = new StringBuilder();
            sb.AppendLine("MASS EDIT SYNTAX");
            sb.AppendLine("A script is one or more commands separated by ';'. A command is stages separated by ':'.");
            sb.AppendLine("Write \\; or \\: for a literal ; or : inside a value or search.");
            sb.AppendLine("  param <param search>: <row search>: <field search>: <field operation> <arguments>;");
            sb.AppendLine("  param <param search>: <row search>: <row operation> <arguments>;");
            sb.AppendLine("  <global operation> <arguments>;");
            sb.AppendLine("A search stage may join several searches with &&, and ! in front of a search negates it.");
            sb.AppendLine("Do not use 'selection' searches: they depend on what the user has selected in the editor.");
            sb.AppendLine();
            sb.AppendLine("EXAMPLES");
            sb.AppendLine("  param EquipParamWeapon: id 1000000: weight: = 2.5;");
            sb.AppendLine("  param EquipParamWeapon: name Dagger: weight: * 1.2;");
            sb.AppendLine("  param EquipParamWeapon: prop wepType 1 && !id 1000000: attackBasePhysics: + 10;");
            sb.AppendLine();

            AppendCommands(sb, "PARAM SEARCH (first stage after 'param')", me.PSE.VisibleCommands());
            AppendCommands(sb, "ROW SEARCH (also used by find_rows)", me.RSE.VisibleCommands());
            AppendCommands(sb, "FIELD SEARCH", me.CSE.VisibleCommands());
            AppendCommands(sb, "GLOBAL OPERATIONS", me.GlobalOps.AvailableCommands());
            AppendCommands(sb, "ROW OPERATIONS", me.RowOps.AvailableCommands());
            AppendCommands(sb, "FIELD OPERATIONS", me.FieldOps.AvailableCommands());

            sb.AppendLine("ARGUMENTS (an operation argument may be a value or one of these)");
            foreach (var (name, wiki, args) in me.OperationArgs.VisibleArguments())
            {
                sb.AppendLine($"  {name}{ArgsText(args)}{WikiText(wiki)}");
            }

            return sb.ToString();
        }, cancellationToken);
    }

    [McpServerTool(Name = "list_param_banks", Title = "List loaded param banks", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the primary, vanilla, and loaded aux/comparison regulation banks (ordered newest to oldest).")]
    public static Task<string> ListParamBanks(CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var data = editor.Project.Handler.ParamData;

            var auxBanks = data.SortedAuxBanks
                .Select(kv => new
                {
                    name = kv.Key,
                    paramCount = kv.Value?.Params?.Count ?? 0,
                    version = kv.Value?.ParamVersion ?? 0
                })
                .ToList();

            return ToJson(new
            {
                primary = new
                {
                    name = "primary",
                    paramCount = data.PrimaryBank?.Params?.Count ?? 0,
                    version = data.PrimaryBank?.ParamVersion ?? 0
                },
                vanilla = new
                {
                    name = "vanilla",
                    paramCount = data.VanillaBank?.Params?.Count ?? 0,
                    version = data.VanillaBank?.ParamVersion ?? 0
                },
                auxBanks
            });
        }, cancellationToken);
    }

    [McpServerTool(Name = "load_aux_regulation", Title = "Load regulation file for comparison", Destructive = false, OpenWorld = false)]
    [Description("Loads an older regulation.bin (or param file) from disk as an aux bank so it can be inspected and compared.")]
    public static async Task<string> LoadAuxRegulation(
        [Description("Full path to the regulation.bin or param file.")] string path,
        [Description("Optional: display name for this bank. Defaults to the file name.")] string name = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw Error($"File not found: '{path}'");

        var paramData = await McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            return editor.Project.Handler.ParamData;
        }, cancellationToken);

        var bankName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(path) : name.Trim();
        if (string.IsNullOrWhiteSpace(name) &&
            (bankName.Equals("regulation.bin", StringComparison.OrdinalIgnoreCase) ||
             bankName.Equals("Data0.bdt", StringComparison.OrdinalIgnoreCase) ||
             bankName.Equals("enc_regulation.bnd.dcx", StringComparison.OrdinalIgnoreCase)))
        {
            var dirName = Path.GetFileName(Path.GetDirectoryName(path));
            bankName = $"{dirName} ({bankName})";
        }

        var ok = await paramData.SetupAuxBankFromFile(path, bankName);
        if (!ok)
            throw Error($"Failed to load regulation/param file '{path}' as '{bankName}'.");

        var paramCount = paramData.AuxBanks.TryGetValue(bankName, out var loaded) ? loaded?.Params?.Count ?? 0 : 0;
        return ToJson(new { loaded = true, name = bankName, paramCount });
    }

    [McpServerTool(Name = "get_row_history", Title = "Compare row across all versions", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Compares a row across primary, all loaded aux regulation banks (newest to oldest), and vanilla. " +
                 "Shows which versions have the row and which fields changed across versions.")]
    public static Task<string> GetRowHistory(
        [Description("Param name.")] string param,
        [Description("Row ID.")] int id,
        [Description("Optional: only these fields (internal names).")] string[] fields = null,
        [Description("Only return fields that differ across at least two versions where the row exists. Default true.")] bool onlyChanges = true,
        [Description("When several rows share the ID: which one (0 = first). Default 0.")] int occurrence = 0,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var data = editor.Project.Handler.ParamData;

            var banks = new List<(string name, ParamBank bank)> { ("primary", data.PrimaryBank) };
            foreach (var kv in data.SortedAuxBanks)
            {
                banks.Add((kv.Key, kv.Value));
            }
            if (data.VanillaBank != null)
            {
                banks.Add(("vanilla", data.VanillaBank));
            }

            var bankRows = new List<(string name, Param param, Param.Row row)>();
            foreach (var (bankName, bank) in banks)
            {
                Param p = null;
                bank?.Params?.TryGetValue(param, out p);
                var r = GetRowAtOccurrence(p, id, occurrence);
                bankRows.Add((bankName, p, r));
            }

            var presentBanks = bankRows.Where(b => b.row != null).ToList();
            if (presentBanks.Count == 0)
                throw Error($"Row {id} was not found in param '{param}' in any loaded bank.");

            var refParam = presentBanks[0].param;
            var meta = GetParamMeta(editor, refParam);

            IEnumerable<Param.Column> columns = refParam.Columns;
            if (fields != null && fields.Length > 0)
                columns = fields.Select(f => RequireColumn(editor, refParam, f));

            var fieldResults = new List<object>();
            foreach (var col in columns)
            {
                var fieldName = col.Def.InternalName;
                var fm = GetFieldMeta(editor, meta, col.Def);
                var valuesByBank = new Dictionary<string, string>();
                var distinctValues = new HashSet<string>();

                foreach (var (bankName, p, r) in bankRows)
                {
                    if (r == null || p == null)
                        continue;

                    var targetCol = p.Columns.FirstOrDefault(c => c.Def.InternalName == fieldName);
                    if (targetCol == null)
                        continue;

                    var val = r[targetCol].Value;
                    var formatted = FormatValue(val);
                    var enumName = EnumName(fm, val);
                    var display = enumName != null ? $"{formatted} ({enumName})" : formatted;
                    valuesByBank[bankName] = display;
                    distinctValues.Add(formatted);
                }

                if (onlyChanges && distinctValues.Count <= 1)
                    continue;

                fieldResults.Add(new { field = fieldName, values = valuesByBank });
            }

            return ToJson(new
            {
                param,
                id,
                versionsPresent = bankRows.Select(b => new { bank = b.name, present = b.row != null, name = NullIfEmpty(b.row?.Name) }).ToList(),
                fieldCount = fieldResults.Count,
                fields = fieldResults
            });
        }, cancellationToken);
    }

    [McpServerTool(Name = "compare_param_banks", Title = "Compare two param banks", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Compares a param (or a specific row) between two banks ('primary', 'vanilla', or any aux bank name). " +
                 "If rowId is omitted, lists added/removed/modified row IDs; if rowId is given, lists differing fields.")]
    public static Task<string> CompareParamBanks(
        [Description("Param name.")] string param,
        [Description("Newer/target bank ('primary', 'vanilla', or aux bank name). Default 'primary'.")] string bankA = "primary",
        [Description("Older/baseline bank ('primary', 'vanilla', or aux bank name). Default 'vanilla'.")] string bankB = "vanilla",
        [Description("Optional: compare a single row ID in detail (field-by-field diff).")] int? rowId = null,
        [Description("Max rows to return when rowId is omitted (up to 500). Default 100.")] int limit = 100,
        [Description("When several rows share the ID: which one (0 = first). Default 0.")] int occurrence = 0,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            var editor = RequireParamEditor(RequireProject());
            var resolvedA = ResolveBank(editor, bankA);
            var resolvedB = ResolveBank(editor, bankB);

            Param paramA = null;
            Param paramB = null;
            resolvedA?.Params?.TryGetValue(param, out paramA);
            resolvedB?.Params?.TryGetValue(param, out paramB);

            if (paramA == null)
                throw Error($"Param '{param}' was not found in bank '{bankA}'.");
            if (paramB == null)
                throw Error($"Param '{param}' was not found in bank '{bankB}'.");

            if (rowId.HasValue)
            {
                var rA = GetRowAtOccurrence(paramA, rowId.Value, occurrence);
                var rB = GetRowAtOccurrence(paramB, rowId.Value, occurrence);
                if (rA == null && rB == null)
                    throw Error($"Row {rowId.Value} not found in '{param}' in either '{bankA}' or '{bankB}'.");

                var meta = GetParamMeta(editor, paramA);
                var diffs = new List<object>();

                if (rA != null && rB != null)
                {
                    foreach (var colA in paramA.Columns)
                    {
                        var colB = paramB.Columns.FirstOrDefault(c => c.Def.InternalName == colA.Def.InternalName);
                        if (colB == null)
                            continue;

                        var valA = rA[colA].Value;
                        var valB = rB[colB].Value;
                        var type = (ParamEditorPseudoColumn.None, colA).GetColumnType();
                        if (ParamUtils.IsValueDiff(ref valA, ref valB, type))
                        {
                            var fm = GetFieldMeta(editor, meta, colA.Def);
                            diffs.Add(new
                            {
                                field = colA.Def.InternalName,
                                bankA = FormatValue(valA),
                                bankB = FormatValue(valB),
                                enumA = EnumName(fm, valA),
                                enumB = EnumName(fm, valB)
                            });
                        }
                    }
                }

                return ToJson(new
                {
                    param,
                    rowId = rowId.Value,
                    bankA,
                    bankB,
                    inBankA = rA != null,
                    inBankB = rB != null,
                    nameA = NullIfEmpty(rA?.Name),
                    nameB = NullIfEmpty(rB?.Name),
                    diffCount = diffs.Count,
                    diffs
                });
            }

            var cap = Math.Clamp(limit, 1, MaxRowsPerCall);
            var mapA = new Dictionary<int, Param.Row>();
            foreach (var r in paramA.Rows) mapA.TryAdd(r.ID, r);
            var mapB = new Dictionary<int, Param.Row>();
            foreach (var r in paramB.Rows) mapB.TryAdd(r.ID, r);

            var added = new List<object>();
            var removed = new List<object>();
            var modified = new List<object>();

            foreach (var (id, rA) in mapA)
            {
                if (!mapB.TryGetValue(id, out var rB))
                {
                    if (added.Count < cap) added.Add(new { id, name = NullIfEmpty(rA.Name) });
                }
                else
                {
                    bool changed = false;
                    foreach (var colA in paramA.Columns)
                    {
                        var colB = paramB.Columns.FirstOrDefault(c => c.Def.InternalName == colA.Def.InternalName);
                        if (colB == null) continue;
                        var vA = rA[colA].Value;
                        var vB = rB[colB].Value;
                        if (ParamUtils.IsValueDiff(ref vA, ref vB, (ParamEditorPseudoColumn.None, colA).GetColumnType()))
                        {
                            changed = true;
                            break;
                        }
                    }
                    if (changed && modified.Count < cap)
                    {
                        modified.Add(new { id, name = NullIfEmpty(rA.Name) });
                    }
                }
            }

            foreach (var (id, rB) in mapB)
            {
                if (!mapA.ContainsKey(id) && removed.Count < cap)
                {
                    removed.Add(new { id, name = NullIfEmpty(rB.Name) });
                }
            }

            return ToJson(new
            {
                param,
                bankA,
                bankB,
                addedCount = added.Count,
                removedCount = removed.Count,
                modifiedCount = modified.Count,
                added,
                removed,
                modified
            });
        }, cancellationToken);
    }
    #endregion

    #region Write
    [McpServerTool(Name = "set_fields", Title = "Set row fields", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Sets one or more fields of one row, as one undoable edit. Values are text: numbers, true/false for " +
                 "bool fields, or an enum value's name. Returns the old and new values.")]
    public static Task<string> SetFields(
        [Description("Param name.")] string param,
        [Description("Row ID.")] int id,
        [Description("Field internal name to new value, e.g. {\"weight\": \"2.5\", \"sortId\": \"100\"}.")] Dictionary<string, string> values,
        [Description("When several rows share the ID: which one (0 = first). Default 0.")] int occurrence = 0,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            RequireEditsAllowed();
            var editor = RequireParamEditor(RequireProject());
            var p = RequireParam(Bank(editor), param);
            var row = RequireRow(p, id, occurrence);
            var meta = GetParamMeta(editor, p);

            if (values == null || values.Count == 0)
                throw Error("No values given.");

            var actions = new List<EditorAction>();
            var changes = new List<object>();

            // Parse everything first, so a bad value leaves the row untouched
            foreach (var (field, text) in values)
            {
                var col = RequireColumn(editor, p, field);
                var cell = row[col];
                var newValue = ParseValue(col.Def, GetFieldMeta(editor, meta, col.Def), text);
                var oldValue = cell.Value;

                if (Equals(oldValue, newValue) || (oldValue is byte[] a && newValue is byte[] b && a.SequenceEqual(b)))
                    continue;

                // Boxed: the action sets Value on this cell, which writes through to the row
                actions.Add(new PropertiesChangedAction(CellValueProperty, (object)cell, newValue));
                changes.Add(new { field = col.Def.InternalName, from = FormatValue(oldValue), to = FormatValue(newValue) });
            }

            if (actions.Count == 0)
                return ToJson(new { changed = 0, message = "All fields already had these values." });

            var compound = new CompoundAction(actions)
            {
                DisplayName = $"AI edit: {changes.Count} field(s) of {p.ParamType} row {row.ID}"
            };

            if (!editor.ActionManager.ExecuteAction(compound))
                throw Error("Smithbox refused the edit (a save may be running). Try again in a moment.");

            return ToJson(new { changed = changes.Count, changes });
        }, cancellationToken);
    }

    [McpServerTool(Name = "duplicate_row", Title = "Duplicate a param row", Destructive = false, OpenWorld = false)]
    [Description("Copies a row to a new ID (as one undoable edit). Use set_fields afterwards to change the copy.")]
    public static Task<string> DuplicateRow(
        [Description("Param name.")] string param,
        [Description("ID of the row to copy.")] int sourceId,
        [Description("ID for the copy. Must not be in use.")] int newId,
        [Description("Optional: name for the copy. Default: the source row's name.")] string newName = null,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            RequireEditsAllowed();
            var editor = RequireParamEditor(RequireProject());
            var p = RequireParam(Bank(editor), param);
            var source = RequireRow(p, sourceId);

            if (p.Rows.Any(r => r.ID == newId))
                throw Error($"{p.ParamType} already has a row with ID {newId}.");

            var clone = new Param.Row(source) { ID = newId };
            if (newName != null)
                clone.Name = newName;

            // Not appended, not replacing: the copy is inserted in ID order
            var action = new AddParamsAction(editor, p, "legacystring", new List<Param.Row> { clone }, false, false);

            if (!editor.ActionManager.ExecuteAction(action))
                throw Error("Smithbox refused the edit (a save may be running). Try again in a moment.");

            return ToJson(new { param = p.ParamType, id = newId, name = NullIfEmpty(clone.Name), copiedFrom = sourceId });
        }, cancellationToken);
    }

    [McpServerTool(Name = "run_mass_edit", Title = "Run a mass edit", Destructive = true, OpenWorld = false)]
    [Description("Runs a mass edit script (see get_mass_edit_help), as one undoable edit. Use it for changes to many " +
                 "rows or fields. Returns Smithbox's result message.")]
    public static Task<string> RunMassEdit(
        [Description("The script, e.g. 'param EquipParamWeapon: name Dagger: weight: * 1.2;'.")] string script,
        CancellationToken cancellationToken = default)
    {
        return McpMainThread.Run(() =>
        {
            RequireEditsAllowed();
            var editor = RequireParamEditor(RequireProject());
            var view = editor.ViewHandler.ActiveView;

            if (string.IsNullOrWhiteSpace(script))
                throw Error("The script is empty.");

            var result = view.MassEdit.ExecuteMassEdit(script, view.GetPrimaryBank(), view.Selection);

            if (result == null)
                throw Error("The mass edit returned no result.");

            if (result.Type != ParamMassEditResultType.SUCCESS)
                throw Error($"Mass edit failed ({result.Type}): {result.Information}");

            return ToJson(new { success = true, result = result.Information });
        }, cancellationToken);
    }
    #endregion

    #region Helpers
    private static ParamBank ResolveBank(ParamEditorScreen editor, string bankName)
    {
        var data = editor.Project.Handler.ParamData;
        if (string.IsNullOrWhiteSpace(bankName) || bankName.Equals("primary", StringComparison.OrdinalIgnoreCase))
            return data.PrimaryBank;

        if (bankName.Equals("vanilla", StringComparison.OrdinalIgnoreCase))
            return data.VanillaBank;

        var match = data.AuxBanks.FirstOrDefault(kv => kv.Key.Equals(bankName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match.Value != null)
            return match.Value;

        throw Error($"Param bank '{bankName}' not found. Call list_param_banks to see available banks.");
    }

    private static Param.Row GetRowAtOccurrence(Param param, int id, int occurrence)
    {
        if (param == null)
            return null;

        int seen = 0;
        foreach (var r in param.Rows)
        {
            if (r.ID == id)
            {
                if (seen == occurrence)
                    return r;
                seen++;
            }
        }
        return null;
    }

    private static string NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

    private static string RequireParamName(ParamBank bank, Param p) => bank.Params.FirstOrDefault(e => e.Value == p).Key;

    private static string RefText(ParamRef r)
    {
        var text = r.ParamName;

        if (!string.IsNullOrEmpty(r.ConditionField))
            text += $" (when {r.ConditionField} = {r.ConditionValue})";

        if (r.Offset != 0)
            text += $" (ID offset {r.Offset})";

        return text;
    }

    private static bool IsDefault(object value)
    {
        return value switch
        {
            null => true,
            string s => s.Length == 0,
            byte[] bytes => bytes.All(b => b == 0),
            float f => f == 0,
            double d => d == 0,
            IConvertible c => c.ToDecimal(System.Globalization.CultureInfo.InvariantCulture) == 0,
            _ => false
        };
    }

    private static void AppendCommands(StringBuilder sb, string header, IEnumerable<(string name, string[] args, string wiki)> commands)
    {
        sb.AppendLine(header);
        foreach (var (name, args, wiki) in commands)
        {
            sb.AppendLine($"  {name}{ArgsText(args)}{WikiText(wiki)}");
        }
        sb.AppendLine();
    }

    private static string ArgsText(string[] args) => args == null || args.Length == 0 ? "" : " " + string.Join(" ", args.Select(a => $"<{a}>"));

    private static string WikiText(string wiki) => string.IsNullOrWhiteSpace(wiki) ? "" : $" : {wiki.Replace("\n", " ").Trim()}";
    #endregion
}
