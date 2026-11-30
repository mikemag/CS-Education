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
