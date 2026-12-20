import fs from "node:fs";

const files = [
  "Views/Admin/Letterhead.cshtml",
  "Views/Shared/_LetterheadLayer.cshtml",
  "Views/Letters/Create.cshtml",
  "Views/Letters/_Form.cshtml"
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
console.log(`Validated ${checked} inline JavaScript blocks across ${files.length} Razor views.`);
