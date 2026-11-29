# CK.Engine.ReaDI

Calls the [ReaDI] methods of the engine handlers when what their parameters require is available: no orchestration code, only actions and what they return for the other actions.

`ReaDIEngine` runs a tree of scopes (`IReaDIScope<TParent>`). Its handlers are the objects of the host and the
implementations of the engine attributes (`EngineAttributeImpl`) whose class carries `[ReaDI]`. An action designates its
scope and its step by its parameters (`Starting<T>`, `Ending<T>`, `OnError<T>`, `Closed<T>`) and returns a product for
the other actions.

See the [README](https://github.com/signature-opensource/CK-Engine/blob/stable/CK.Engine.ReaDI/README.md).
