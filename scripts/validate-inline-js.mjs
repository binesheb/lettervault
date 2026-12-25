import fs from "node:fs";
import assert from "node:assert/strict";
import vm from "node:vm";

const files = [
  "Views/Admin/Letterhead.cshtml",
  "Views/Shared/_LetterheadLayer.cshtml",
  "Views/Letters/Create.cshtml",
  "Views/Letters/_Form.cshtml",
  "Views/Shared/_DocumentPreviewScript.cshtml",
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

const letterForm = fs.readFileSync("Views/Shared/_DocumentPreviewScript.cshtml", "utf8");
const legacyShowroomBlock = letterForm.indexOf("const block = root.querySelector('#previewShowroomDetailsBlock')");
const nullGuard = letterForm.indexOf("if (!block) return;", legacyShowroomBlock);
if (legacyShowroomBlock < 0 || nullGuard < legacyShowroomBlock) {
  throw new Error("The legacy showroom preview updater must tolerate semantic layouts with no legacy showroom block.");
}

console.log(`Validated ${checked} inline JavaScript blocks across ${files.length} Razor views and checked Letterhead Studio interaction invariants.`);

// Exercise the actual shared preview script with a lightweight DOM fixture.
// A blank server-rendered value must still have a node available for live updates.
const layer = fs.readFileSync("Views/Shared/_LetterheadLayer.cshtml", "utf8");
assert(!layer.includes("if (!string.IsNullOrWhiteSpace(value))"), "Visible semantic placeholders must render even when initially blank.");
const layerScript = [...layer.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/gi)][0][1];
const field = (binding, initial = "", overflow = "wrap") => ({
  dataset: { placeholderBinding: binding, baseFontSize: "10", widthMm: "10", heightMm: "5", overflow },
  textContent: initial,
  style: {}
});
const select = (value, textContent, dataset = {}) => ({
  value, selectedOptions: [{ textContent, dataset }], addEventListener(event, callback) { this[event] = callback; }
});
const input = value => ({
  value, addEventListener(event, callback) { this[event] = callback; }
});
const controls = {
  Showroom: select("First", "First", {}),
  Department: select("HR", "HR"),
  letterDate: input("2026-12-22"),
  letterSubject: input("Subject")
};
const nodes = {
  addressBlock: field("showroom.addressBlock"),
  phone: field("showroom.phone"),
  name: field("showroom.name"),
  date: field("letter.date"),
  department: field("letter.department"),
  subject: field("letter.subject", "", "shrink"),
  reference: field("letter.reference", "JSPL/CO/HR/2026-27/000001")
};
const fixture = fields => ({ querySelectorAll: () => Object.values(fields) });
const doc = { ...fixture(nodes), getElementById: id => controls[id] };
const browser = {};
vm.runInNewContext(layerScript, { document: doc, window: browser });
assert.equal(nodes.phone.textContent, "");
assert.equal(nodes.date.textContent, "22 December 2026");
Object.assign(controls.Showroom, { value: "Second", selectedOptions: [{ textContent: "Second", dataset: { phone: "+91 12345", display: "Second", addressBlock: "JAYALAKSHMI SILKS PRIVATE LIMITED\nSecond\nMain Road\nKerala, 682028" } }] });
controls.Showroom.change();
assert.equal(nodes.phone.textContent, "+91 12345");
assert.equal(nodes.name.textContent, "Second");
assert.equal(nodes.addressBlock.textContent, controls.Showroom.selectedOptions[0].dataset.addressBlock);
controls.letterSubject.value = "A".repeat(200);
controls.letterSubject.input();
assert.equal(nodes.subject.style.fontSize, "5pt");
const cloned = { addressBlock: field("showroom.addressBlock", "stale"), phone: field("showroom.phone", "stale"), subject: field("letter.subject", "stale", "shrink"), date: field("letter.date", "stale") };
browser.letterVaultSyncSemanticPlaceholders(fixture(cloned));
assert.equal(cloned.phone.textContent, "+91 12345");
assert.equal(cloned.addressBlock.textContent, nodes.addressBlock.textContent);
assert.equal(cloned.subject.textContent, controls.letterSubject.value);
assert.equal(cloned.subject.style.fontSize, nodes.subject.style.fontSize);
assert.equal(cloned.date.textContent, nodes.date.textContent);
controls.letterSubject.value = "OK";
controls.letterSubject.change();
assert.equal(nodes.subject.style.fontSize, "10pt");
controls.Showroom.value = "";
controls.Showroom.change();
assert.equal(nodes.phone.textContent, "");
assert.equal(nodes.name.textContent, "");
assert.equal(nodes.addressBlock.textContent, "");
controls.Department.value = "";
controls.Department.change();
assert.equal(nodes.department.textContent, "");
assert.equal(nodes.reference.textContent, "JSPL/CO/HR/2026-27/000001");
const staticNode = field("letter.date", "15 December 2026");
vm.runInNewContext(layerScript, { document: { ...fixture([staticNode]), getElementById: () => null }, window: {} });
assert.equal(staticNode.textContent, "15 December 2026", "Read-only letters must retain server-rendered values.");
const create = fs.readFileSync("Views/Shared/_DocumentPreviewScript.cshtml", "utf8");
const makePage = create.slice(create.indexOf("const makePage ="), create.indexOf("const removeContinuationPages ="));
assert(makePage.indexOf("window.letterVaultSyncSemanticPlaceholders?.(page)") > makePage.indexOf("pageTemplate.cloneNode(true)"));
assert(makePage.indexOf("window.letterVaultSyncSemanticPlaceholders?.(page)") < makePage.indexOf("pagesHost.appendChild(page)"));
console.log("Verified semantic preview updates, blank fields, date formatting, font shrink/reset, read-only rendering, and continuation-page refresh.");

assert(makePage.includes('page.classList.add("is-continuation")'), "Continuation preview must use the shorter body start and hide first-page fields.");
assert(create.includes('page.classList.toggle("is-nonfinal", index !== pages.length - 1)'), "Attribution must only be visible on the final preview page.");

assert(studio.includes("input.disabled = !item || (key === 'Visible' && isRequiredAddress)"), "The mandatory address block must not be accidentally hidden in Studio.");
assert(studio.includes("item.Visible = item.Binding === 'showroom.addressBlock' || input.checked"), "Studio must retain visibility for the mandatory address block.");

// All editable/read-only draft views use one browser pagination implementation.
for (const file of ["Views/Letters/Create.cshtml", "Views/Letters/_Form.cshtml", "Views/Letters/Details.cshtml"]) {
  assert(fs.readFileSync(file, "utf8").includes('<partial name="_DocumentPreviewScript" />'));
}
const tokens = create.slice(create.indexOf("const collectTextTokens ="), create.indexOf("const appendToken ="));
const tokenFixture = { Node: { TEXT_NODE: 3, ELEMENT_NODE: 1 } };
vm.runInNewContext(tokens + "\nresult = collectTextTokens({nodeType:3,nodeValue:'one two three'});", tokenFixture);
assert.deepEqual(Array.from(tokenFixture.result, x => x.value), ["one", " ", "two", " ", "three"]);
assert(create.includes("body.append(wrappedTable)"), "CKEditor wrapped tables must be appended to the preview DOM.");
