// Disable slow, non-flow analyzers before Ghidra auto-analysis.
// Run with analyzeHeadless -preScript DisableSlowAnalyzers.java.
import ghidra.app.script.GhidraScript;
import ghidra.framework.options.Options;
import ghidra.program.model.listing.Program;

public class DisableSlowAnalyzers extends GhidraScript {
    @Override
    public void run() throws Exception {
        Options opts = currentProgram.getOptions(Program.ANALYSIS_PROPERTIES);
        String[] needles = {
            "decompiler parameter", "aggressive instruction", "ascii strings",
            "format string", "demangler", "embedded media", "function id",
            "create address tables", "stack variables"
        };
        int n = 0;
        for (String name : opts.getOptionNames()) {
            String lower = name.toLowerCase();
            for (String needle : needles) {
                if (lower.contains(needle)) {
                    try {
                        opts.setBoolean(name, false);
                        println("disabled analyzer option: " + name);
                        n++;
                    } catch (Exception e) {
                        println("skip " + name + ": " + e.getMessage());
                    }
                    break;
                }
            }
        }
        println("disabled " + n + " analyzer options");
    }
}
