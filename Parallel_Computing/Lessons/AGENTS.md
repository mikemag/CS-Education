# Writing lessons for this course

Write for a high school student who can trace a loop and is meeting much of the hardware for the first time.
Use Lessons 1–3 as voice references. The instructor and the student are figuring something out together.

- Once students have seen the sensor loop, assume they remember it. A brief reminder of the equation is enough.
  Spend the explanation on what's new in this lesson. In Lesson 4, go straight from
  `z[i] = 2 * x[i] + y[i]` to how one register can hold four floats and one instruction can work on all four.
- Call one sensor measurement a **sample** and the whole data set a **recording**. Use those terms in prose,
  code, and program output. For example, read four samples from a recording and report time per sample.
- Give the student a reason to care before asking them to read a table, run a command, or learn a term.
  A surprising timing, a plausible bug, or a question left open by their own code can do that.
- Make each worked example understandable on the page. Give the inputs, the reason for the operation, and
  enough of the result to follow it. When pointing to a method, identify it as part of the example program
  and tell students what they can check there.
- Introduce a term when the reader has something to attach it to. Show what happens in a familiar example,
  give it a name in plain language, and use the name while the example is still in view.
- When introducing an idea, link to approachable docs and point students to the section worth reading.
  Microsoft's table of common SIMD operations gives students a few things to try. Save a detailed reference
  like the Intel Intrinsics Guide for a specific lookup, such as “Which instruction does `_mm256_add_ps` use?”
- Let the instructor have a point of view. Use “I” for a choice you want to explain and “we” for work the
  class is doing together. Contractions, humor, and asides are welcome where they'd come naturally aloud.
  Give precise bounds, units, commands, and hardware details when the student needs them.
- Give a question room to land. Answer the question that moves the explanation along. When asking for a
  prediction, give the student a chance to test it and come back to it. Space out separate exercises.
- Spend words where a student has reasoning to do. Walk one value through the tricky part. When showing real
  assembly or a long listing, tell the student what to look for and how much they need to understand today.
  Put a hardware wrinkle where it explains something visible in the example.

## Two examples to write by

**Introducing a term.** In Lesson 3 the instructor tries 64 samples per call for a recording of length 130.
The student can see the three ranges, including the last two samples, before the sentence “Those are
three **chunks**.” Follow that order when a definition sounds like something a student would have to memorize.
[Lesson 3, chunk size](03-cpu-threads.md#how-much-work-belongs-in-one-parallelfor-iteration)

**Making detail worth reading.** In Lesson 2 the instructor has been calling memory slow, then stops to ask,
“Okay, so I keep saying \"slow\" and \"fast\". What are we talking about here?” Now the cache-latency table
answers a question the reader has, and the exact cycle counts are welcome. Look for that moment when deciding
where a table or a detailed explanation belongs.
[Lesson 2, caches](02-processor-basics.md#caches-and-how-ludicrously-slow-memory-is)

## Drawing lesson figures with Excalidraw

- **Choose a question a student can answer by looking.** “Which lane makes the first write past the
  worker’s boundary?” earns a drawing. “How many lanes does your machine use?” earns a run of the
  program. Reuse an earlier figure when students can answer the new question by tracing it again.
- **Lay out the worked example before styling it.** Take the indices, values, and bounds from the lesson
  code. Give each sample a fixed-width cell. Align corresponding lanes across steps and use the same
  cell width in side-by-side comparisons. In the [14-sample example](figures/simd-fourteen-samples.svg),
  the split falls *between* indices 6 and 7. Brackets show which four samples fit together, and hatching
  lets the student count each worker’s leftovers even in grayscale.
- **Start from the nearest editable figure.** The [load–compute–store drawing](figures/simd-load-compute-store.excalidraw)
  has the course lettering (Virgil, `fontFamily: 1`), warm paper (`#fffdf8`), dark ink (`#202d35`),
  teal strokes (`#076c67`), and amber hatching. Keep the grid precise and use a light hand-drawn stroke
  (`roughness: 1`). Keep labels as editable text and group cells with their labels so they move together.
- **Keep one source for each figure.** A connected Excalidraw editor or MCP can edit the scene directly.
  For repeated geometry, writing native `.excalidraw` JSON locally also works. Compute positions from
  a shared origin and cell width, give elements unique IDs, and retain their seeds across revisions.
  Save the scene in `Lessons/figures/` and render its matching SVG with the Excalidraw CLI.
  Use the commands below whenever you add or edit a figure.
- **Check the picture where the student reads it.** Embed the SVG next to the worked example with a
  relative Markdown link and alt text that conveys the result. Render it at lesson width and trace one
  sample yourself. Check that arrows point the right way, brackets end at the intended cell edges, and
  the lettering clears the hatching. Verify every displayed value or group against the code. For a
  style comparison, show both versions at the same scale with identical content and layout.
- **Revisit the workflow when a lesson gives us a reason.** If reviewing a figure takes repeated
  exports and file handoffs, bring up an Excalidraw MCP connection. If collaborators need to edit the
  same saved drawings across lessons, check whether Excalidraw+ would meet that need. Tell the
  instructor what happened, which step would get easier, and the simplest option that would help.
  Verify current capabilities and any price before recommending a change. Ask whether the benefit is
  worth the setup or cost before connecting a service or changing plans. Keep using the local files
  while the instructor considers it.

### Render a lesson figure on this Mac

From a fresh terminal, select the Node version in `figures/.node-version` and render the edited scene.
The script writes the SVG beside its source with the same basename. You can pass several scenes in one call.

```sh
cd /Users/mike/dev/CS-Education/Parallel_Computing/Lessons/figures
fnm use
./render.sh gpu-launch-grid.excalidraw
```

This Mac has Node 24.11.1 and Chrome installed. The script runs Excalidraw CLI 1.3.0 locally through
`npx`. The CLI requires Node 22 or newer. Zero padding keeps the export at the dimensions of the drawing.

For a temporary PNG preview, run these commands from the same shell:

```sh
npx --yes @excalidraw/cli@1.3.0 render gpu-launch-grid.excalidraw --padding 0 --out /tmp/gpu-launch-grid.png
open /tmp/gpu-launch-grid.png
```
