import fs from "node:fs";

const files = [
  "Views/Admin/Letterhead.cshtml",
  "Views/Shared/_LetterheadLayer.cshtml",
  "Views/Letters/Create.cshtml",
  "Views/Letters/_Form.cshtml",
  "Views/Shared/_Layout.cshtml"
];

let checked = 0;
for (const file of files) {
  const content = fs.readFileSync(file, "utf8");
  const scripts = [...content.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/gi)];
  for (const [index, match] of scripts.entries()) {
    try {
      // Parse only. Razor view scripts are browser code and are never executed here.
      new Function(match[1]);
    } catch (error) {
      throw new Error(`${file} inline script ${index + 1}: ${error.message}`);
    }
    checked++;
  }
}
const studio = fs.readFileSync("Views/Admin/Letterhead.cshtml", "utf8");
const sampleDeclaration = studio.indexOf("const sample =");
const shrinkPreview = studio.indexOf("if (item.Visible && item.Overflow === 'shrink' && sample)");
if (sampleDeclaration < 0 || shrinkPreview < sampleDeclaration) {
  throw new Error("Letterhead Studio shrink preview must read the sample value only after it is declared.");
}
if (studio.includes("if (!item.Visible) return;")) {
  throw new Error("Hidden placeholders must remain rendered as selectable ghost items in Letterhead Studio.");
}
if (!studio.includes("const effectiveValue = direction === 1") ||
    !studio.includes("value: effectiveValue")) {
  throw new Error("Boundary dragging must begin from the effective visible guide position.");
}

const letterForm = fs.readFileSync("Views/Letters/_Form.cshtml", "utf8");
const legacyShowroomBlock = letterForm.indexOf("const block = page.querySelector('#previewShowroomDetailsBlock')");
const nullGuard = letterForm.indexOf("if (!block) return;", legacyShowroomBlock);
if (legacyShowroomBlock < 0 || nullGuard < legacyShowroomBlock) {
  throw new Error("The legacy showroom preview updater must tolerate semantic layouts with no legacy showroom block.");
}

console.log(`Validated ${checked} inline JavaScript blocks across ${files.length} Razor views and checked Letterhead Studio interaction invariants.`);
