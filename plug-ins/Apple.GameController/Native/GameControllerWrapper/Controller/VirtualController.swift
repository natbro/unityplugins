//
//  VirtualController.swift
//  GameControllerWrapper
//
//  Bridges GCVirtualController in its hidden mode, where the engine draws the on-screen controls and this only
//  translates the values it is given into GCController events.
//
//  Hidden mode is deliberate. The system's own overlay is a UIView above the game's surface, which pulls the Apple
//  compositor into the frame path and can let UIKit's animation loop draw the control's feedback out of step with the
//  input that caused it. The input is not late, but it looks late, which a player reads as input lag just the same.
//  Letting the engine draw removes both.
//

import Foundation
import GameController

#if os(iOS)

/// Maps the tokens the managed side sends onto the framework's own element names.
///
/// The tokens are stable strings rather than the GCInput constants themselves, so the managed side never has to know
/// or duplicate the constant values; the framework stays the only place they are spelled out.
@available(iOS 15.0, *)
private func elementName(forToken token: String) -> String? {
    switch token {
    case "ButtonA": return GCInputButtonA;
    case "ButtonB": return GCInputButtonB;
    case "ButtonX": return GCInputButtonX;
    case "ButtonY": return GCInputButtonY;
    case "DirectionPad": return GCInputDirectionPad;
    case "LeftThumbstick": return GCInputLeftThumbstick;
    case "RightThumbstick": return GCInputRightThumbstick;
    case "LeftShoulder": return GCInputLeftShoulder;
    case "RightShoulder": return GCInputRightShoulder;
    case "LeftTrigger": return GCInputLeftTrigger;
    case "RightTrigger": return GCInputRightTrigger;
    case "ButtonMenu": return GCInputButtonMenu;
    case "ButtonOptions": return GCInputButtonOptions;
    case "LeftThumbstickButton": return GCInputLeftThumbstickButton;
    case "RightThumbstickButton": return GCInputRightThumbstickButton;
    default: return nil;
    }
}

/// One virtual controller at a time, which is what the framework models and what a game needs.
@available(iOS 17.0, *)
private var _virtualController : GCVirtualController? = nil;

#endif

/// Whether this build can host a virtual controller at all.
///
/// Requires iOS 17, not 15: setValue and setPosition arrived in 17, and without them hidden mode has no way to receive
/// input. On anything earlier the managed side reports the feature unavailable and leaves the controls hidden rather
/// than falling back to the system overlay, which is the thing hidden mode exists to avoid.
@_cdecl("GameControllerWrapper_VirtualController_IsSupported")
public func GameControllerWrapper_VirtualController_IsSupported
(
) -> Bool
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        return true;
    }
#endif
    return false;
}

/// Creates a virtual controller with the given elements, without connecting it.
///
/// - Parameter elements: comma-separated tokens, for example "ButtonA,LeftThumbstick,LeftShoulder".
@_cdecl("GameControllerWrapper_VirtualController_Create")
public func GameControllerWrapper_VirtualController_Create
(
    elements : char_p
) -> Bool
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        // Replacing an existing one silently would leave the old controller connected and unreachable.
        if (_virtualController != nil) {
            _virtualController!.disconnect();
            _virtualController = nil;
        }

        let tokens = elements.toString().split(separator: ",").map { String($0).trimmingCharacters(in: .whitespaces) };
        var names = Set<String>();

        for token in tokens {
            if let name = elementName(forToken: token) {
                names.insert(name);
            }
        }

        if (names.isEmpty) {
            return false;
        }

        let configuration = GCVirtualController.Configuration();
        configuration.elements = names;

        // The whole point: the engine draws, and this only translates values.
        configuration.isHidden = true;

        _virtualController = GCVirtualController(configuration: configuration);
        return true;
    }
#endif
    return false;
}

/// Connects the virtual controller, after which it appears as an ordinary GCController.
@_cdecl("GameControllerWrapper_VirtualController_Connect")
public func GameControllerWrapper_VirtualController_Connect
(
    onComplete : @escaping SuccessCallback
)
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        guard let controller = _virtualController else {
            onComplete();
            return;
        }

        controller.connect { error in
            // The managed side learns about the controller itself through the ordinary connection handler, the same
            // way it would for a physical one, so this only reports that the attempt finished.
            onComplete();
        }
        return;
    }
#endif
    onComplete();
}

/// Disconnects and releases the virtual controller.
@_cdecl("GameControllerWrapper_VirtualController_Disconnect")
public func GameControllerWrapper_VirtualController_Disconnect
(
)
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        _virtualController?.disconnect();
        _virtualController = nil;
    }
#endif
}

/// Sets a button or trigger value, clamped by the framework to 0...1.
@_cdecl("GameControllerWrapper_VirtualController_SetButton")
public func GameControllerWrapper_VirtualController_SetButton
(
    element : char_p,
    value : Float
)
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        guard let controller = _virtualController,
              let name = elementName(forToken: element.toString()) else {
            return;
        }

        controller.setValue(CGFloat(value), forButtonElement: name);
    }
#endif
}

/// Sets a thumbstick or d-pad position, each axis clamped by the framework to -1...1.
@_cdecl("GameControllerWrapper_VirtualController_SetDirectionPad")
public func GameControllerWrapper_VirtualController_SetDirectionPad
(
    element : char_p,
    x : Float,
    y : Float
)
{
#if os(iOS)
    if #available(iOS 17.0, *) {
        guard let controller = _virtualController,
              let name = elementName(forToken: element.toString()) else {
            return;
        }

        controller.setPosition(CGPoint(x: CGFloat(x), y: CGFloat(y)), forDirectionPadElement: name);
    }
#endif
}
