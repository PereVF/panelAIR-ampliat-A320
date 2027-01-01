const {
  Document, Packer, Paragraph, TextRun, HeadingLevel, AlignmentType,
  Table, TableRow, TableCell, WidthType, BorderStyle, ShadingType,
  LevelFormat, Header, ImageRun
} = require('docx');
const fs = require('fs');
const path = require('path');

const SHOTS = path.join(__dirname, "shots");
const BLUE = "1F6FC0", INK = "18222A", GREY = "667480", LIGHT = "EAF1F8", LINE = "C8CDD4";

// ---------- helpers ----------
const refs = [];
function numbering() {
  return {
    config: refs.map(r => ({
      reference: r,
      levels: [{
        level: 0, format: LevelFormat.DECIMAL, text: "%1.", alignment: AlignmentType.START,
        style: { run: { bold: true, color: INK }, paragraph: { indent: { left: 460, hanging: 300 } } }
      }]
    })).concat([{
      reference: "bullets",
      levels: [{
        level: 0, format: LevelFormat.BULLET, text: "\u2022", alignment: AlignmentType.START,
        style: { paragraph: { indent: { left: 460, hanging: 260 } } }
      }]
    }])
  };
}
function R(name) { refs.push(name); return name; }

function section(title) {
  return new Paragraph({
    heading: HeadingLevel.HEADING_1,
    shading: { type: ShadingType.CLEAR, fill: LIGHT, color: "auto" },
    spacing: { before: 300, after: 150 },
    border: { left: { style: BorderStyle.SINGLE, size: 24, color: BLUE, space: 8 } },
    children: [new TextRun({ text: title, bold: true, color: BLUE, size: 30 })]
  });
}
function body(text, opts = {}) {
  return new Paragraph({
    spacing: { after: opts.after ?? 120 },
    keepNext: !!opts.keepNext,
    children: [new TextRun({ text, color: opts.color ?? INK, italics: !!opts.italics, bold: !!opts.bold, size: 22 })]
  });
}
function note(text) {
  return new Paragraph({ spacing: { after: 140 }, children: [new TextRun({ text, color: GREY, italics: true, size: 21 })] });
}
function step(ref, text) {
  return new Paragraph({ numbering: { reference: ref, level: 0 }, spacing: { after: 90 }, children: [new TextRun({ text, color: INK, size: 22 })] });
}
function bullet(text) {
  return new Paragraph({ numbering: { reference: "bullets", level: 0 }, spacing: { after: 90 }, children: [new TextRun({ text, color: INK, size: 22 })] });
}
function img(file, w, h, caption) {
  const data = fs.readFileSync(path.join(SHOTS, file));
  const out = [new Paragraph({
    alignment: AlignmentType.CENTER, spacing: { before: 60, after: caption ? 40 : 140 },
    children: [new ImageRun({ type: "png", data, transformation: { width: w, height: h } })]
  })];
  if (caption) out.push(new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 160 },
    children: [new TextRun({ text: caption, italics: true, color: GREY, size: 19 })] }));
  return out;
}
function table(headers, rows, w1) {
  const TOTAL = 9360, c1 = w1 ?? 2600, c2 = TOTAL - c1;
  const cell = (txt, header, width) => new TableCell({
    width: { size: width, type: WidthType.DXA },
    margins: { top: 60, bottom: 60, left: 120, right: 120 },
    shading: header ? { type: ShadingType.CLEAR, fill: BLUE, color: "auto" } : undefined,
    children: [new Paragraph({ keepNext: true, keepLines: true, children: [new TextRun({ text: txt, bold: header, color: header ? "FFFFFF" : INK, size: 21 })] })]
  });
  const mkRow = (cells, header) => new TableRow({ cantSplit: true, children: [cell(cells[0], header, c1), cell(cells[1], header, c2)] });
  return new Table({
    width: { size: TOTAL, type: WidthType.DXA }, columnWidths: [c1, c2],
    borders: {
      top: { style: BorderStyle.SINGLE, size: 4, color: LINE }, bottom: { style: BorderStyle.SINGLE, size: 4, color: LINE },
      left: { style: BorderStyle.SINGLE, size: 4, color: LINE }, right: { style: BorderStyle.SINGLE, size: 4, color: LINE },
      insideHorizontal: { style: BorderStyle.SINGLE, size: 4, color: LINE }, insideVertical: { style: BorderStyle.SINGLE, size: 4, color: LINE }
    },
    rows: [mkRow(headers, true), ...rows.map(r => mkRow(r, false))]
  });
}
const gap = () => new Paragraph({ spacing: { after: 80 }, children: [] });

// ---------- content ----------
const children = [];

children.push(new Paragraph({ spacing: { after: 40 }, children: [new TextRun({ text: "panelAIR App", bold: true, color: INK, size: 52 })] }));
children.push(new Paragraph({
  spacing: { after: 220 },
  border: { bottom: { style: BorderStyle.SINGLE, size: 12, color: BLUE, space: 6 } },
  children: [new TextRun({ text: "User Manual  \u00b7  Version 1.0  \u00b7  January 2027", color: BLUE, size: 26, bold: true })]
}));

// Installation
children.push(section("Installation"));
R("inst");
children.push(step("inst", "Download the panelAIR App ZIP file from the download link."));
children.push(step("inst", "Right-click the ZIP file and choose Extract All."));
children.push(step("inst", "Place the panelAIR App folder anywhere on your PC (Desktop or Documents recommended)."));
children.push(step("inst", "Open the folder and double-click panelAIR_App_v1-0.exe."));
children.push(note("If Windows shows \u201cWindows protected your PC\u201d, click More info and then Run anyway. You do not need to install anything else."));
children.push(body("The first time, panelAIR App sets itself up with a short guide \u2014 see First start."));

// Setup Wizard
children.push(section("First start"));
children.push(body("The first time you run panelAIR App, it opens a short guide that prepares your PC for you \u2014 you don\u2019t set anything up by hand. On each step, just press the orange button and allow Windows if it asks. When the step turns green, press Next."));
children.push(body("The guide only shows the steps your setup needs, and does the work itself. In a minute or two it says \u201cYou\u2019re ready to fly.\u201d"));
children.push(note("The guide starts in DEMO. Enter your licence code when it asks (or later, from \u2699 \u203a LICENCE) to use the full version on the panelAIR screen."));

// Licences
children.push(section("Licences"));
children.push(body("panelAIR App needs a licence to run on the panelAIR screen. There are two licences, each with its own code:"));
children.push(...img("licence_m.png", 500, 306, "\u2699 \u203a LICENCE \u2014 each licence, its code and its status."));
children.push(table(
  ["Licence", "Covers"],
  [
    ["G1000", "G1000 / G3000 aircraft and the TBM 930"],
    ["A320", "Airbus A320 \u2014 main panel, overhead and pedestal"]
  ],
  2400
));
children.push(gap());
children.push(body("To activate a licence:"));
R("lic");
children.push(step("lic", "Open \u2699 \u203a LICENCE."));
children.push(step("lic", "Next to the licence, press Enter code."));
children.push(step("lic", "Type the e-mail of your order and your licence code."));
children.push(step("lic", "Press Activate on this PC."));
children.push(note("Your licence codes are in the e-mail of your order. You need an internet connection to activate. Each code works on one PC at a time: activating it on a new PC moves it there."));

// Using
children.push(section("Using panelAIR App"));
R("use");
children.push(step("use", "Start your simulator (MSFS 2020, MSFS 2024 or X-Plane 12) and load an aircraft."));
children.push(step("use", "panelAIR App detects the aircraft and shows the matching panel on the panelAIR screen."));
children.push(step("use", "Touch the panel to operate it, and use your rotAIR / pulsAIR knobs."));
children.push(body("The aircraft displays (PFD, ND, ECAM\u2026) do not appear by themselves \u2014 you bring them into the panel once, as explained below."));

// Pop-outs
children.push(section("Filling the displays (pop-outs)"));
children.push(body("The panel has empty \u201choles\u201d where the aircraft displays go. Each hole shows which display it needs and how to bring it out. You do this once per flight; panelAIR App then keeps each display in its hole, behind the panel."));
children.push(...img("cur.png", 600, 338, "Each empty hole shows the display it needs. Green = do this one next."));
children.push(body("In MSFS:", { bold: true, after: 60, keepNext: true }));
children.push(body("Hold RIGHT ALT and click the display in the cockpit. The display pops out and panelAIR App places it in its hole."));
children.push(body("In X-Plane:", { bold: true, after: 60, keepNext: true }));
children.push(body("Click the display in the cockpit, then click the pop-out button (\u29c9) on the floating window. panelAIR App places it in its hole."));
children.push(note("Follow the green hole first, then the grey ones. If a click does nothing, the green hint stays \u2014 try again."));

// Aux bar
children.push(section("The aux bar (\u2699)"));
children.push(body("Tap the \u2699 button at the top-left of the panelAIR screen to open the aux bar along the bottom. Tap it again (now an \u00d7) to close it."));
children.push(...img("aux_bar2.png", 624, 50, "The aux bar."));
children.push(table(
  ["Option", "What it does"],
  [
    ["FS CONNECTION", "Shows the simulator and the aircraft panelAIR App has detected, plus the app version."],
    ["TBM 930 / G1000 / A320", "Choose the cockpit by hand. Normally panelAIR App picks it from the aircraft; the current one is highlighted."],
    ["SETUP WIZARD", "Open the setup steps again (see First start)."],
    ["LICENCE", "Activate or check your licences."],
    ["Show knob zones while turning", "When on, the touch zones of a knob appear while you turn it."],
    ["Show DDRMI (FlightFactor)", "Shows the DDRMI instrument on the main panel (FlightFactor A320)."],
    ["Volume + / \u2013", "Turns the PC volume up or down."],
    ["[Full Screen] \u00b7 MSFS FOCUS \u00b7 CAM IN/EXT", "For MSFS only: switch it full screen / window, bring it to the front, and change between cockpit and outside view."],
    ["\u00d7 EXIT panelAIR", "Closes panelAIR App."]
  ],
  3000
));

// DEMO
children.push(section("DEMO mode"));
children.push(body("panelAIR App runs in full only on the panelAIR screen and with at least one licence (G1000 or A320) activated. Until both are in place, it runs in DEMO mode: in a window, for 10 minutes per aircraft type."));
children.push(body("So it stays in DEMO if the panelAIR screen is not connected, or if no licence is activated \u2014 even with one, without the other. To leave DEMO, connect the panelAIR screen and enter your licence code (\u2699 \u203a LICENCE)."));

// Troubleshooting
children.push(section("If something doesn\u2019t work"));
children.push(bullet("The panel stays empty or shows the wrong aircraft: make sure the aircraft is fully loaded in the simulator. panelAIR App shows the panel a few seconds after the aircraft is ready."));
children.push(bullet("MSFS controls don\u2019t respond: check that SFS Link is installed (\u2699 \u203a SETUP WIZARD) and restart MSFS once after installing it."));
children.push(bullet("A display won\u2019t pop out in X-Plane (FlightFactor A320): close X-Plane and start it again, then pop out the displays."));
children.push(bullet("The screen is too small or off to one side: run \u2699 \u203a SETUP WIZARD \u203a Screen Position and set the panelAIR screen to 200 %."));
children.push(bullet("The touch screen doesn\u2019t respond: run \u2699 \u203a SETUP WIZARD \u203a Touch Screen again, and check the panelAIR screen USB cable is connected."));

// Setup steps reference (appendix)
children.push(section("Setup steps (reference)"));
children.push(body("panelAIR App sets these up for you on first start \u2014 you don\u2019t normally need this page. If you skipped a step, or want to change one later, open \u2699 \u203a SETUP WIZARD and press the step you need:"));
children.push(...img("wizard.png", 624, 256, "\u2699 \u203a SETUP WIZARD \u2014 redo or change any step."));
children.push(table(
  ["Step", "What it does"],
  [
    ["Screen Position", "Places the panelAIR screen next to your main screen and sets its Scale to 200 %, using Windows Display Settings."],
    ["Touch Screen", "Makes the panelAIR screen respond to your finger. panelAIR App closes, Windows\u2019 touch setup opens, and the app opens again by itself."],
    ["SFSmonitor", "Only if a rotAIR / pulsAIR is connected. Installs and starts SFSmonitor, which connects your devices to MSFS."],
    ["SFS Link", "Only if MSFS is installed. Installs SFS Link, which connects panelAIR App with MSFS. Not needed for X-Plane."],
    ["Windows Gestures", "Turns off the Windows swipe-from-edge menus, so your fingers only move the panel."],
    ["TBM 930 Setup", "Only for MSFS 2020. The TBM 930 needs a free add-on (opens the download page)."]
  ],
  2400
));

// ---------- document ----------
const doc = new Document({
  numbering: numbering(),
  styles: {
    default: {
      document: { run: { font: "Segoe UI", size: 22, color: INK } },
      heading1: { run: { font: "Segoe UI", size: 30, bold: true, color: BLUE }, paragraph: { spacing: { before: 300, after: 150 }, keepNext: true } }
    }
  },
  sections: [{
    properties: { page: { margin: { top: 1000, bottom: 1000, left: 1100, right: 1100 } } },
    headers: {
      default: new Header({
        children: [new Paragraph({
          border: { bottom: { style: BorderStyle.SINGLE, size: 4, color: LINE, space: 4 } },
          tabStops: [{ type: AlignmentType.RIGHT, position: 9360 }],
          children: [
            new TextRun({ text: "panelAIR App \u00b7 User Manual", color: GREY, size: 16 }),
            new TextRun({ text: "\twww.simflightservices.com", color: BLUE, size: 16 })
          ]
        })]
      })
    },
    children
  }]
});

Packer.toBuffer(doc).then(buf => {
  const out = process.argv[2] || "panelAIR_App_Manual.docx";
  fs.writeFileSync(out, buf);
  console.log("written " + out + " (" + buf.length + " bytes)");
});
