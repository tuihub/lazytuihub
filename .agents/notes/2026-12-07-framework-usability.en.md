---
status: implemented
category: repository
---
# Framework capabilities must be usable

English | [中文](2026-12-07-framework-usability.zh.md)

## Effective standard

For LazyTuiHub, a framework capability that is not usable enough for its intended consumer is equivalent to an absent capability. This is a long-term maintenance standard for all framework facilities, including plugins, workflow planning and execution, resources, DAO access, APIs, UI and development tooling. It is not specific to the MVP or to native UI.

A public type, a successful internal call or a working demonstration establishes only that a mechanism exists. A delivered capability must let its intended user perform the supported task through the abstraction offered to them. Its inputs, state changes, outcomes and limitations must be understandable at that level. Ordinary usage should not depend on discovering undocumented lower-layer conditions or copying framework internals.

## The consumer's abstraction

A plugin author should be able to compose the promised operation, reason about its behavior and start diagnosing a failure through the public contract, examples and diagnostics. A user of an execution plan should see why a workflow is unavailable or failed. A DAO consumer should understand which backend features and lifetimes its selected access mode requires. A GUI author should be able to explain state and lifecycle through the supported UI framework rather than routinely repairing a second renderer's internals.

This does not require the framework to hide every implementation detail or prevent inspection of lower layers. Diagnostics can identify a backend or platform failure and provide the detail needed to investigate it. The public layer must explain the relevant dependency and outcome instead of presenting an unexplained empty result, apparent success or inaccessible state.

## What the framework stands behind

The framework owns the behavior and lifecycle it promises across its internal layers. Within the declared supported conditions, it supplies a coherent normal path, reports failures at a useful boundary and handles its own resource and state transitions. If a normal use case repeatedly requires the consumer to patch mounting, ownership, dispatch or recovery below that boundary, the capability is incomplete and the framework must fix or redesign it, narrow the published promise honestly, or withdraw it.

Standing behind a capability does not mean guaranteeing that every operation succeeds. It does not authorize silent retries, fabricated results, hidden data loss, or swallowing uncertain outcomes. Network failure, unavailable resources and caller-owned business decisions remain real. Make their consequences and any supported recovery available at the layer where the consumer works.

## Deliberate advanced access

Backend-specific DAO operations, native connections, custom controls and other advanced entry points remain valid when their costs and responsibilities are explicit. A consumer may deliberately choose a lower-level contract. That choice differs from forcing ordinary users of a higher-level promise to escape it before the promised task works.

Business plugins still own business semantics, permissions and their declared data. The framework does not take over those responsibilities merely to make an API convenient. The [defensive-posture policy](2026-11-16-defensive-posture.en.md) continues to govern trust boundaries, validation, limits, compatibility and maintenance trade-offs.

## Review and maintenance

Judge a capability from representative consumer work, including the failures and lifecycle transitions material to that work. Select evidence appropriate to the risk: a clear contract, an executable example, focused tests, diagnostic output or an actual interaction can each contribute. This standard does not mandate one test form, a fixed checklist, complete automation, or a new gate for every capability.

Evaluate future maintenance ownership separately from sunk implementation effort. Passing narrow tests or investing substantial effort does not oblige the project to keep an abstraction that fails this standard. Conversely, an implementation fault does not establish that an entire language or ecosystem is unsuitable. The [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md) illustrates that distinction.

This Note adopts the standard; it does not certify every existing capability. Apply it when designing, reviewing and changing framework facilities. Revise this repository policy through the ordinary Note lifecycle, preserving frozen content and keeping its AGENTS.md entry current.
