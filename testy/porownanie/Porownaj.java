import java.io.*; import java.util.*; import java.util.jar.*;
import org.objectweb.asm.*; import org.objectweb.asm.tree.*;
/** Porównuje dwie wersje klas (np. wydany APK i przebudowany): jakie metody są wołane, pod iloma blokadami i pod jakim catch. */
public class Porownaj {
    static Map<String, Map<String, Integer>> wczytaj(String jar) throws Exception {
        Map<String, Map<String, Integer>> w = new TreeMap<>();
        try (JarFile j = new JarFile(jar)) { for (JarEntry e : Collections.list(j.entries())) { if (!e.getName().endsWith(".class") || !e.getName().matches("(pl/cctvg|org/konradszewcctvg)/.*")) continue;
            ClassNode c = new ClassNode(); new ClassReader(j.getInputStream(e).readAllBytes()).accept(c, ClassReader.SKIP_DEBUG | ClassReader.SKIP_FRAMES);
            for (MethodNode m : c.methods) w.put(c.name + "." + m.name + m.desc, metoda(c, m)); } }
        return w;
    }
    static List<Integer> dalej(InsnList l, int i) {
        AbstractInsnNode a = l.get(i); int op = a.getOpcode(); List<Integer> r = new ArrayList<>();
        if (a instanceof JumpInsnNode x) { r.add(l.indexOf(x.label)); if (op != Opcodes.GOTO) r.add(i + 1); }
        else if (a instanceof LookupSwitchInsnNode x) { r.add(l.indexOf(x.dflt)); for (LabelNode y : x.labels) r.add(l.indexOf(y)); }
        else if (a instanceof TableSwitchInsnNode x) { r.add(l.indexOf(x.dflt)); for (LabelNode y : x.labels) r.add(l.indexOf(y)); }
        else if (op != Opcodes.ATHROW && !(op >= Opcodes.IRETURN && op <= Opcodes.RETURN)) r.add(i + 1);
        return r;
    }
    static Map<String, Integer> metoda(ClassNode c, MethodNode m) {
        Map<String, Integer> r = new TreeMap<>(); InsnList l = m.instructions; int n = l.size(); if (n == 0) return r;
        int[] g = new int[n]; Arrays.fill(g, -1); ArrayDeque<Integer> q = new ArrayDeque<>(); g[0] = (m.access & Opcodes.ACC_SYNCHRONIZED) != 0 ? 1 : 0; q.add(0);
        while (!q.isEmpty()) { int i = q.poll(); AbstractInsnNode a = l.get(i); int d = g[i]; List<Integer> nast = new ArrayList<>(); int op = a.getOpcode(), dd = d;
            if (op == Opcodes.MONITORENTER) dd++; if (op == Opcodes.MONITOREXIT) dd = Math.max(0, dd - 1);
            if (a instanceof JumpInsnNode x) { nast.add(l.indexOf(x.label)); if (op != Opcodes.GOTO) nast.add(i + 1); }
            else if (a instanceof LookupSwitchInsnNode x) { nast.add(l.indexOf(x.dflt)); for (LabelNode y : x.labels) nast.add(l.indexOf(y)); }
            else if (a instanceof TableSwitchInsnNode x) { nast.add(l.indexOf(x.dflt)); for (LabelNode y : x.labels) nast.add(l.indexOf(y)); }
            else if (op != Opcodes.ATHROW && !(op >= Opcodes.IRETURN && op <= Opcodes.RETURN)) nast.add(i + 1);
            for (TryCatchBlockNode t : m.tryCatchBlocks) if (op >= 0 && l.indexOf(t.start) <= i && i < l.indexOf(t.end)) { int h = l.indexOf(t.handler); if (g[h] < 0) { g[h] = d; q.add(h); } }
            for (int k : nast) if (k < n && g[k] < 0) { g[k] = dd; q.add(k); } }
        for (int i = 0; i < n; i++) if (g[i] >= 0) { if (l.get(i) instanceof LdcInsnNode x && x.cst instanceof String y && y.length() > 2) r.merge("\"" + y + "\"", 1, Integer::sum); if (l.get(i) instanceof FieldInsnNode x && !x.name.contains("$") && (x.getOpcode() == Opcodes.PUTFIELD || x.getOpcode() == Opcodes.PUTSTATIC)) r.merge("zapis " + x.name, 1, Integer::sum); }
        // co dzieje się w pętli: dekompilator potrafi wciągnąć close() z „finally” do środka pętli
        boolean[] petla = new boolean[n]; for (int i = 0; i < n; i++) if (g[i] >= 0 && l.get(i) instanceof MethodInsnNode) { BitSet b = new BitSet(n); q.clear(); q.addAll(dalej(l, i)); while (!q.isEmpty() && !petla[i]) { int k = q.poll(); if (k >= n || b.get(k)) continue; b.set(k); if (k == i) petla[i] = true; q.addAll(dalej(l, k)); } }
        for (int i = 0; i < n; i++) if (g[i] >= 0 && l.get(i) instanceof MethodInsnNode x) {
            if (x.owner.matches("java/lang/(StringBuilder|String|Integer|Long|Boolean|Double|Float|Math|Object|Throwable|AssertionError)|java/util/.*") || x.name.startsWith("access$") || x.name.contains("$$Nest") || x.name.equals("<init>") && x.owner.matches("(pl/cctvg|org/konradszewcctvg)/.*")) continue;
            TreeSet<String> ct = new TreeSet<>(); for (TryCatchBlockNode t : m.tryCatchBlocks) if (l.indexOf(t.start) <= i && i < l.indexOf(t.end) && t.type != null && !t.type.endsWith("Throwable")) ct.add(t.type.replaceAll(".*/", ""));
            r.merge(x.owner.replaceAll(".*/", "") + "." + x.name + (g[i] > 0 ? " [blokada]" : "") + (petla[i] ? " [pętla]" : "") + (ct.isEmpty() ? "" : " catch " + ct), 1, Integer::sum); }
        // pętle i liczniki: dekompilator potrafi zgubić „i++” i zrobić pętlę bez końca
        int licz = 0; for (int i = 0; i < n; i++) if (g[i] >= 0) { if (l.get(i) instanceof IincInsnNode) licz++; if ((l.get(i).getOpcode() == Opcodes.IADD || l.get(i).getOpcode() == Opcodes.ISUB) && i > 0 && l.get(i - 1).getOpcode() >= Opcodes.ICONST_M1 && l.get(i - 1).getOpcode() <= Opcodes.SIPUSH) licz++; }
        r.put("#liczniki=" + licz, 1);
        return r;
    }
    public static void main(String[] a) throws Exception {
        PrintStream o = new PrintStream(System.out, true, "UTF-8"); var A = wczytaj(a[0]); var B = wczytaj(a[1]); int rozne = 0;
        // klasy anonimowe mają inne numery, więc szukamy takiej samej treści w tej samej klasie zewnętrznej
        A.entrySet().removeIf(e -> e.getKey().matches(".*\\$\\d+\\..*") && (e.getValue().isEmpty() || e.getKey().contains(".<init>") || B.entrySet().stream().anyMatch(b -> b.getKey().split("\\$")[0].equals(e.getKey().split("\\$")[0]) && b.getKey().replaceAll(".*\\.", "").equals(e.getKey().replaceAll(".*\\.", "")) && b.getValue().keySet().equals(e.getValue().keySet()))));
        for (var e : A.entrySet()) { var b = B.get(e.getKey()); if (b == null) { if (!e.getKey().contains("access$") && !e.getKey().contains("$$")) o.println("BRAK  " + e.getKey()); continue; }
            TreeSet<String> u = new TreeSet<>(e.getValue().keySet()); u.removeAll(b.keySet()); TreeSet<String> p = new TreeSet<>(b.keySet()); p.removeAll(e.getValue().keySet());
            if (u.isEmpty() && p.isEmpty()) continue; rozne++; o.println("RÓŻNA " + e.getKey()); for (String x : u) o.println("     - " + x); for (String x : p) o.println("     + " + x); }
        o.println(A.size() + " metod, różnych: " + rozne);
    }
}
