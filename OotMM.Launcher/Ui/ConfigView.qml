import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

Item {
    id: view

    property var vm

    Flickable {
        anchors.fill: parent
        contentHeight: column.implicitHeight + 56
        clip: true
        boundsBehavior: Flickable.StopAtBounds
        ScrollBar.vertical: ScrollBar { }

        ColumnLayout {
            id: column
            width: Math.min(view.width - 48, 1040)
            x: (view.width - width) / 2
            y: Math.max(28, (view.height - implicitHeight) / 2)
            spacing: 14

            BracketFrame {
                Layout.fillWidth: true
                implicitHeight: 112
                fill: "#1C150B"
                padding: 20

                RowLayout {
                    anchors.fill: parent
                    spacing: 18

                    Triforce {
                        Layout.preferredWidth: 52
                        Layout.preferredHeight: 46
                    }

                    ColumnLayout {
                        id: titleColumn
                        Layout.fillWidth: true
                        Layout.minimumWidth: implicitWidth
                        spacing: 2

                        Text {
                            text: "OoTMM PC"
                            color: theme.accentBright
                            font.family: theme.font
                            font.pixelSize: 34
                            font.weight: Font.DemiBold
                        }

                        Text {
                            text: "OCARINA OF TIME  ×  MAJORA'S MASK"
                            color: theme.dim
                            font.family: theme.font
                            font.pixelSize: 12
                            font.letterSpacing: 3
                        }
                    }

                    ColumnLayout {
                        id: seedColumn

                        readonly property real room: Math.max(160, parent.width - titleColumn.implicitWidth - 52 - 52 - 3 * 18)

                        Layout.alignment: Qt.AlignRight | Qt.AlignVCenter
                        Layout.maximumWidth: room
                        spacing: 1

                        Text {
                            Layout.alignment: Qt.AlignRight
                            text: "Quest seed"
                            color: theme.dim
                            font.family: theme.font
                            font.pixelSize: 12
                        }

                        Text {
                            Layout.alignment: Qt.AlignRight
                            Layout.maximumWidth: seedColumn.room
                            text: view.vm.hasSeed ? view.vm.seedTitle : "No seed chosen"
                            color: view.vm.hasSeed ? theme.success : theme.faint
                            font.family: theme.font
                            font.pixelSize: 22
                            fontSizeMode: Text.HorizontalFit
                            minimumPixelSize: 15
                            elide: Text.ElideMiddle
                            horizontalAlignment: Text.AlignRight

                            ToolTip.visible: seedHover.hovered && view.vm.seedPath.length > 0
                            ToolTip.text: view.vm.seedTitle + "\nID " + view.vm.seedId + "\n" + view.vm.seedPath

                            HoverHandler {
                                id: seedHover
                            }
                        }

                        Row {
                            Layout.alignment: Qt.AlignRight
                            spacing: 6

                            Text {
                                width: Math.min(implicitWidth, Math.max(40, seedColumn.room - changeSeed.implicitWidth - 6))
                                visible: view.vm.hasSeed
                                text: view.vm.seedDescription + "  ·"
                                elide: Text.ElideRight
                                color: theme.dim
                                font.family: theme.font
                                font.pixelSize: 13
                            }

                            LinkButton {
                                id: changeSeed
                                text: view.vm.hasSeed ? "change" : "choose a seed"
                                onClicked: view.vm.browseSeed()
                            }
                        }
                    }

                    PixelIcon {
                        name: "MajoraMask"
                        smooth: true
                        mipmap: true
                        Layout.preferredWidth: 52
                        Layout.preferredHeight: 52
                    }
                }
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.hasSeedError
                horizontalAlignment: Text.AlignRight
                wrapMode: Text.WordWrap
                text: view.vm.seedError
                color: theme.error
                font.family: theme.font
                font.pixelSize: 13
            }

            RowLayout {
                Layout.fillWidth: true
                spacing: 14

                GameTile {
                    Layout.fillWidth: true
                    Layout.preferredWidth: 1
                    Layout.alignment: Qt.AlignTop
                    card: view.vm.ootCard
                    onOpenMods: {
                        mods.card = view.vm.ootCard
                        mods.open()
                    }
                    onOpenModels: {
                        models.isOot = true
                        models.open()
                    }
                }

                GameTile {
                    Layout.fillWidth: true
                    Layout.preferredWidth: 1
                    Layout.alignment: Qt.AlignTop
                    card: view.vm.mmCard
                    onOpenMods: {
                        mods.card = view.vm.mmCard
                        mods.open()
                    }
                    onOpenModels: {
                        models.isOot = false
                        models.open()
                    }
                }
            }

            Rectangle {
                id: session
                readonly property var rules: view.vm.rules
                readonly property int rev: rules.revision
                readonly property bool multi: !rules.isSolo
                Layout.fillWidth: true
                implicitHeight: sessionColumn.implicitHeight + 28
                radius: 8
                color: theme.panel
                border.width: 1
                border.color: theme.alpha(theme.accent, 0.3)

                ColumnLayout {
                    id: sessionColumn
                    x: 16
                    y: 14
                    width: parent.width - 32
                    spacing: 10

                    RowLayout {
                        Layout.fillWidth: true
                        spacing: 10

                        PixelIcon {
                            name: "MoonsTear"
                            Layout.preferredWidth: 28
                            Layout.preferredHeight: 28
                        }

                        ColumnLayout {
                            Layout.fillWidth: true
                            spacing: 1

                            Text {
                                text: session.multi ? session.rules.connectionStatus : "Solo game"
                                color: theme.accentBright
                                font.family: theme.font
                                font.pixelSize: 15
                                font.weight: Font.DemiBold
                            }

                            Text {
                                Layout.fillWidth: true
                                elide: Text.ElideRight
                                text: session.multi
                                      ? (session.rules.playerName.length > 0 ? "Playing as " + session.rules.playerName : "No player name set")
                                      : "These rules apply to games you play solo on this launcher."
                                color: theme.dim
                                font.family: theme.font
                                font.pixelSize: 12
                            }
                        }

                        LinkButton {
                            visible: session.multi
                            text: "Connection…"
                            onClicked: rulesPopup.show("connection")
                        }
                    }

                    RowLayout {
                        Layout.fillWidth: true
                        spacing: 10

                        Text {
                            text: session.rules.isPlayer ? "Rules set by the host" : "Session rules"
                            color: theme.accentBright
                            font.family: theme.font
                            font.pixelSize: 14
                            font.weight: Font.DemiBold
                        }

                        Text {
                            Layout.fillWidth: true
                            elide: Text.ElideRight
                            text: session.rules.isPlayer ? "You can view them from the Session tab once connected."
                                : session.rev >= 0 && session.rules.changedCount > 0 ? session.rules.changedCount + " changed from default"
                                : "All defaults"
                            color: theme.dim
                            font.family: theme.font
                            font.pixelSize: 12
                        }

                        GoldButton {
                            visible: !session.rules.isPlayer
                            filled: true
                            text: "Edit rules"
                            onClicked: rulesPopup.show("tracker")
                        }
                    }

                    GridLayout {
                        Layout.fillWidth: true
                        visible: !session.rules.isPlayer
                        columns: 2
                        columnSpacing: 18
                        rowSpacing: 6

                        Repeater {
                            model: session.rev >= 0 ? session.rules.summaryCount : 0

                            delegate: RowLayout {
                                id: summaryRow
                                required property int index
                                readonly property string key: session.rev >= 0 ? session.rules.summaryKey(index) : ""
                                Layout.fillWidth: true
                                Layout.preferredWidth: 1
                                spacing: 8

                                Text {
                                    Layout.preferredWidth: 96
                                    text: summaryRow.key.length > 0 ? session.rules.summaryLabel(summaryRow.key) : ""
                                    color: theme.dim
                                    font.family: theme.font
                                    font.pixelSize: 13
                                }

                                Text {
                                    Layout.fillWidth: true
                                    elide: Text.ElideRight
                                    text: session.rev >= 0 && summaryRow.key.length > 0 ? session.rules.summaryValue(summaryRow.key) : ""
                                    color: session.rev >= 0 && summaryRow.key.length > 0 && session.rules.summaryChanged(summaryRow.key) ? theme.accentBright : theme.text
                                    font.family: theme.font
                                    font.pixelSize: 13
                                    ToolTip.visible: summaryHover.hovered && truncated
                                    ToolTip.text: text

                                    HoverHandler {
                                        id: summaryHover
                                    }
                                }
                            }
                        }
                    }
                }
            }

            Text {
                Layout.fillWidth: true
                visible: text.length > 0
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: view.vm.statusMessage
                color: theme.warning
                font.family: theme.font
                font.pixelSize: 13
            }

            Repeater {
                model: view.vm.validationErrors

                delegate: Text {
                    required property var modelData
                    Layout.fillWidth: true
                    horizontalAlignment: Text.AlignHCenter
                    wrapMode: Text.WordWrap
                    text: modelData
                    color: theme.error
                    font.family: theme.font
                    font.pixelSize: 13
                }
            }

            Rectangle {
                Layout.alignment: Qt.AlignHCenter
                Layout.topMargin: 4
                implicitWidth: launch.implicitWidth + 10
                implicitHeight: launch.implicitHeight + 10
                radius: 13
                color: "transparent"
                border.width: 1
                border.color: theme.alpha(theme.accent, 0.4)

                Button {
                    id: launch
                    anchors.centerIn: parent
                    implicitWidth: 340
                    implicitHeight: 48
                    enabled: !view.vm.isSetupInProgress
                    hoverEnabled: true
                    onClicked: view.vm.launch()

                    contentItem: Item {
                        Row {
                            anchors.centerIn: parent
                            spacing: 12

                            PixelIcon {
                                name: "MasterSword"
                                width: 26
                                height: 26
                                anchors.verticalCenter: parent.verticalCenter
                            }

                            Text {
                                anchors.verticalCenter: parent.verticalCenter
                                text: view.vm.launchButtonText
                                color: launch.enabled ? theme.accentInk : theme.dim
                                font.family: theme.font
                                font.pixelSize: 18
                                font.weight: Font.DemiBold
                            }
                        }
                    }

                    background: Rectangle {
                        radius: 9
                        color: !launch.enabled ? theme.raised
                             : launch.down ? theme.accent
                             : launch.hovered ? theme.accentBright : theme.accent
                        border.width: 1.5
                        border.color: launch.enabled ? theme.accentBright : theme.alpha(theme.accent, 0.3)
                    }
                }
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.showSetupHint
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: "First-time setup: each game extracts its ROM assets, then the launcher builds the shared OoTMM gameplay assets."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.showMqHint
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: "This seed uses Master Quest dungeons, so an OoT Master Quest ROM is also needed."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            Row {
                Layout.alignment: Qt.AlignHCenter
                spacing: 8

                Text {
                    text: "Settings save to launcher.ui.json next to the launcher ·"
                    color: theme.faint
                    font.family: theme.font
                    font.pixelSize: 12
                }

                LinkButton {
                    text: "Preview the in-game sidebar"
                    font.pixelSize: 12
                    onClicked: view.vm.previewRuntime()
                }
            }
        }
    }

    ModsPopup {
        id: mods
    }

    ModelsPopup {
        id: models
        config: view.vm
    }

    SessionRulesPopup {
        id: rulesPopup
        rules: view.vm.rules
        config: view.vm
    }
}
