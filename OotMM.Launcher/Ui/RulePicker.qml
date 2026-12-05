import QtQuick
import QtQuick.Controls.Basic

Menu {
    id: picker

    property var choices: []
    property int current: 0
    signal picked(int index)

    padding: 4
    contentWidth: Math.max(0, ...Array.from({ length: count }, (_, i) => itemAt(i).implicitWidth))

    background: Rectangle {
        implicitWidth: 360
        color: theme.raised
        radius: 6
        border.width: 1
        border.color: theme.alpha(theme.accent, 0.6)
    }

    Repeater {
        model: picker.choices

        delegate: GoldMenuItem {
            required property int index
            required property var modelData
            text: (index === picker.current ? "✓  " : "     ") + modelData
            onTriggered: picker.picked(index)
        }
    }
}
