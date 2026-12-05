import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ColumnLayout {
    id: tab

    property var vm

    spacing: 8

    Rectangle {
        Layout.fillWidth: true
        implicitHeight: 24
        radius: 6
        color: theme.bgDeep
        border.width: 1
        border.color: theme.alpha(theme.accent, 0.35)
        clip: true

        Rectangle {
            width: Math.max(0, (parent.width - 2) * (tab.vm ? tab.vm.collectedFraction : 0))
            height: parent.height - 2
            x: 1
            y: 1
            radius: 5
            color: theme.alpha(theme.accent, 0.75)
        }

        Text {
            anchors.centerIn: parent
            text: tab.vm ? tab.vm.summaryText : ""
            color: theme.text
            style: Text.Outline
            styleColor: theme.bgDeep
            font.family: theme.font
            font.pixelSize: 12
            font.weight: Font.DemiBold
        }
    }

    readonly property bool tracking: !!(tab.vm && tab.vm.hasView)

    Text {
        Layout.fillWidth: true
        visible: !tab.tracking
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.waitingText : ""
        color: theme.dim
        font.family: theme.font
        font.pixelSize: 12
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.inLogicText : ""
        color: theme.success
        font.family: theme.font
        font.pixelSize: 12
    }

    Repeater {
        model: tab.vm && tab.vm.noticeText.length > 0 ? tab.vm.noticeText.split("\n") : []

        delegate: RowLayout {
            required property var modelData
            Layout.fillWidth: true
            spacing: 6

            PixelIcon {
                Layout.alignment: Qt.AlignTop
                name: "LensOfTruth"
                Layout.preferredWidth: 16
                Layout.preferredHeight: 16
            }

            Text {
                Layout.fillWidth: true
                wrapMode: Text.WordWrap
                text: modelData
                textFormat: Text.PlainText
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }
        }
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking && !!(tab.vm && tab.vm.showStuckNote)
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.stuckNote : ""
        color: theme.warning
        font.family: theme.font
        font.pixelSize: 12
    }

    Field {
        id: search
        visible: tab.tracking
        Layout.fillWidth: true
        rightPadding: clear.visible ? clear.width + 12 : 9
        placeholderText: "Search checks (Ctrl+F)"
        text: tab.vm ? tab.vm.filterText : ""
        onTextEdited: tab.vm.filterText = text
        onAccepted: focus = false
        Keys.onEscapePressed: {
            tab.vm.filterText = ""
            focus = false
        }

        LinkButton {
            id: clear
            anchors.right: parent.right
            anchors.rightMargin: 9
            anchors.verticalCenter: parent.verticalCenter
            visible: search.text.length > 0
            text: "✕"
            ToolTip.visible: hovered
            ToolTip.delay: 500
            ToolTip.text: "Clear the search"
            onClicked: {
                tab.vm.filterText = ""
                search.forceActiveFocus()
            }
        }
    }

    Shortcut {
        sequences: [StandardKey.Find]
        onActivated: {
            search.forceActiveFocus()
            search.selectAll()
        }
    }

    RowLayout {
        Layout.fillWidth: true
        visible: tab.tracking
        spacing: 10

        GoldCombo {
            Layout.preferredWidth: 140
            visible: !!(tab.vm && tab.vm.showViewPicker)
            model: tab.vm ? tab.vm.viewLabels.split("|") : []
            currentIndex: tab.vm ? tab.vm.viewIndex : -1
            onActivated: index => tab.vm.viewIndex = index
        }

        Text {
            Layout.preferredWidth: 140
            visible: !!(tab.vm && !tab.vm.showViewPicker)
            text: tab.vm ? tab.vm.viewLabel : ""
            color: theme.text
            elide: Text.ElideRight
            font.family: theme.font
            font.pixelSize: 13
        }

        GoldCheck {
            text: "Hide collected"
            wrap: false
            on: tab.vm ? tab.vm.hideCollected : true
            onFlipped: value => tab.vm.hideCollected = value
        }

        GoldCheck {
            text: "In logic"
            wrap: false
            on: tab.vm ? tab.vm.onlyInLogic : true
            ToolTip.visible: hovered
            ToolTip.delay: 500
            ToolTip.text: "Only checks reachable with your current items, per the seed's logic."
            onFlipped: value => tab.vm.onlyInLogic = value
        }
    }

    component ContentFilter: RowLayout {
        id: filter

        property string game
        property string labels
        property string bits
        property int selected
        readonly property var choices: labels.split("|")
        readonly property var choiceBits: bits.split("|").map(Number)
        signal picked(int mask)

        function chosen(index) {
            return index === 0 ? selected === 0 : (selected & (1 << choiceBits[index])) !== 0
        }

        function toggle(index) {
            picked(index === 0 ? 0 : selected ^ (1 << choiceBits[index]))
        }

        function summary() {
            const names = []
            for (let i = 1; i < choices.length; i++) {
                if (chosen(i))
                    names.push(choices[i].replace(/ \(\d+\)$/, ""))
            }
            return names.length > 0 ? names.join(", ") : choices[0]
        }

        Layout.fillWidth: true
        spacing: 8

        Rectangle {
            implicitWidth: 38
            implicitHeight: 20
            radius: 4
            color: theme.alpha(filter.game === "MM" ? theme.mm : theme.gold, 0.16)

            Text {
                anchors.centerIn: parent
                text: filter.game
                color: filter.game === "MM" ? theme.mmBright : theme.goldBright
                font.family: theme.font
                font.pixelSize: 10
            }
        }

        GoldCombo {
            id: combo
            Layout.fillWidth: true
            tint: filter.game === "MM" ? theme.mm : theme.accent
            model: filter.choices
            displayText: filter.summary()
            onActivated: index => {
                if (popup.visible)
                    filter.toggle(index)
            }

            delegate: Item {
                id: choice
                required property int index
                required property var modelData
                width: combo.width
                height: 28

                Accessible.role: Accessible.CheckBox
                Accessible.name: modelData
                Accessible.checkable: true
                Accessible.checked: filter.chosen(index)
                Accessible.onToggleAction: filter.toggle(index)
                Accessible.onPressAction: filter.toggle(index)

                Rectangle {
                    anchors.fill: parent
                    color: hover.containsMouse || combo.highlightedIndex === choice.index
                           ? theme.alpha(combo.tint, 0.15) : "transparent"
                }

                GoldCheck {
                    anchors.verticalCenter: parent.verticalCenter
                    x: 8
                    width: parent.width - 16
                    text: choice.modelData
                    tint: combo.tint
                    on: filter.chosen(choice.index)
                    wrap: false
                    focusPolicy: Qt.NoFocus
                }

                MouseArea {
                    id: hover
                    anchors.fill: parent
                    hoverEnabled: true
                    onClicked: filter.toggle(choice.index)
                }
            }
        }
    }

    ContentFilter {
        visible: tab.tracking && !!(tab.vm && tab.vm.showOotContentFilter)
        game: "OOT"
        labels: tab.vm ? tab.vm.ootContentLabels : "Any contents"
        bits: tab.vm ? tab.vm.ootContentBits : "0"
        selected: tab.vm ? tab.vm.ootContentFilterMask : 0
        onPicked: mask => tab.vm.ootContentFilterMask = mask
    }

    ContentFilter {
        visible: tab.tracking && !!(tab.vm && tab.vm.showMmContentFilter)
        game: "MM"
        labels: tab.vm ? tab.vm.mmContentLabels : "Any contents"
        bits: tab.vm ? tab.vm.mmContentBits : "0"
        selected: tab.vm ? tab.vm.mmContentFilterMask : 0
        onPicked: mask => tab.vm.mmContentFilterMask = mask
    }

    GoldCheck {
        visible: !!(tab.vm && tab.vm.devMode)
        text: "Force-unlock mode"
        tint: theme.error
        on: tab.vm ? tab.vm.forceUnlockMode : false
        ToolTip.visible: hovered
        ToolTip.delay: 500
        ToolTip.text: "Cheat: click an open check to arm it, then click again to force-complete it. The running game grants its item through the normal pipeline."
        onFlipped: value => tab.vm.forceUnlockMode = value
    }

    Text {
        Layout.fillWidth: true
        visible: !!(tab.vm && tab.vm.forceUnlockMode)
        wrapMode: Text.WordWrap
        text: "Cheat active: click an open check, then click again to confirm."
        color: theme.error
        font.family: theme.font
        font.pixelSize: 12
    }

    Rectangle {
        Layout.fillWidth: true
        visible: tab.tracking
        height: 1
        color: theme.alpha(theme.accent, 0.2)
    }

    RowLayout {
        Layout.fillWidth: true
        visible: !!(tab.vm && tab.vm.hiddenMatches > 0)
        spacing: 6

        Text {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: tab.vm ? tab.vm.hiddenMatchesText : ""
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }

        LinkButton {
            text: "Show them"
            font.pixelSize: 12
            onClicked: tab.vm.showAllMatches()
        }
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking && list.count === 0
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.emptyListText : ""
        textFormat: Text.PlainText
        color: theme.faint
        font.family: theme.font
        font.pixelSize: 12
    }

    readonly property var rows: tab.vm ? tab.vm.visibleChecks : []
    onRowsChanged: list.reload()

    ListView {
        id: list
        Layout.fillWidth: true
        Layout.fillHeight: true
        clip: true
        ScrollBar.vertical: ScrollBar { }

        property int seenResetToken: -1
        property bool reloading: false
        property string topKey: ""
        property int topIndex: 0
        property real topOffset: 0

        onContentYChanged: {
            if (reloading || count === 0) {
                return
            }
            const index = indexAt(0, contentY + 1)
            const item = index >= 0 ? itemAtIndex(index) : null
            if (item) {
                topIndex = index
                topOffset = contentY - item.y
                topKey = tab.vm.keyAt(index)
            }
        }

        function reload() {
            const token = tab.vm ? tab.vm.scrollResetToken : 0
            const keep = token === seenResetToken && topKey.length > 0
            seenResetToken = token
            reloading = true
            model = tab.rows
            if (keep && count > 0) {
                const found = tab.vm.indexOfKey(topKey)
                positionViewAtIndex(Math.min(found >= 0 ? found : topIndex, count - 1), ListView.Beginning)
                if (found >= 0) {
                    contentY += topOffset
                }
                returnToBounds()
            } else {
                topKey = ""
            }
            reloading = false
        }

        Component.onCompleted: reload()

        delegate: Item {
            id: row
            required property int index
            readonly property var check: tab.vm.checkAt(index)
            readonly property bool clickable: !!(tab.vm && tab.vm.forceUnlockMode) && !row.check.collected && !row.check.isPending && row.check.checkId.length > 0
            readonly property color nameColor: row.check.isArmed ? theme.error
                                             : row.check.isPending ? theme.warning
                                             : row.check.collected ? theme.success
                                             : row.check.inLogic ? theme.text : theme.faint
            width: list.width - 10
            height: body.implicitHeight + 12

            Rectangle {
                anchors.fill: parent
                color: row.check.isArmed ? theme.alpha(theme.error, 0.15)
                     : hover.hovered && row.clickable ? theme.alpha(theme.accent, 0.08) : "transparent"
            }

            Rectangle {
                anchors.bottom: parent.bottom
                width: parent.width
                height: 1
                color: theme.alpha(theme.accent, 0.1)
            }

            RowLayout {
                id: body
                anchors.left: parent.left
                anchors.right: parent.right
                anchors.verticalCenter: parent.verticalCenter
                spacing: 6

                Rectangle {
                    Layout.alignment: Qt.AlignTop
                    Layout.topMargin: 1
                    implicitWidth: tag.implicitWidth + 10
                    implicitHeight: tag.implicitHeight + 2
                    radius: 4
                    color: theme.alpha(row.check.gameTag === "MM" ? theme.mm : theme.gold, 0.16)

                    Text {
                        id: tag
                        anchors.centerIn: parent
                        text: row.check.gameTag
                        color: row.check.gameTag === "MM" ? theme.mmBright : theme.goldBright
                        font.family: theme.font
                        font.pixelSize: 10
                    }
                }

                ColumnLayout {
                    Layout.fillWidth: true
                    spacing: 1

                    Text {
                        Layout.fillWidth: true
                        wrapMode: Text.WordWrap
                        textFormat: Text.PlainText
                        text: row.check.displayName
                        color: row.nameColor
                        font.family: theme.font
                        font.pixelSize: 13
                    }

                    Text {
                        Layout.fillWidth: true
                        visible: row.check.collected && text.length > 0
                        wrapMode: Text.WordWrap
                        textFormat: Text.PlainText
                        text: row.check.itemText
                        color: theme.dim
                        font.family: theme.font
                        font.pixelSize: 12
                    }
                }

                AbstractButton {
                    id: hintButton
                    Layout.alignment: Qt.AlignTop
                    implicitWidth: 17
                    implicitHeight: 17
                    visible: !!(tab.vm && tab.vm.showHints) && row.check.hasHint && !row.check.collected
                    hoverEnabled: true
                    Accessible.name: "Show what this check requires"
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Show what this check requires"
                    onClicked: tab.vm.showHint(row.index)

                    background: Rectangle {
                        radius: width / 2
                        color: theme.alpha(theme.accent, hintButton.hovered ? 0.4 : 0.2)
                        border.width: 1
                        border.color: hintButton.hovered ? theme.accentBright : theme.alpha(theme.accent, 0.7)
                    }

                    contentItem: Text {
                        text: "?"
                        horizontalAlignment: Text.AlignHCenter
                        verticalAlignment: Text.AlignVCenter
                        color: hintButton.hovered ? theme.accentBright : theme.accent
                        font.family: theme.font
                        font.pixelSize: 11
                        font.weight: Font.DemiBold
                    }
                }
            }

            HoverHandler {
                id: hover
                cursorShape: row.clickable ? Qt.PointingHandCursor : Qt.ArrowCursor
            }

            TapHandler {
                enabled: row.clickable || row.check.isArmed
                onTapped: tab.vm.clickVisible(row.index)
            }
        }
    }

    readonly property bool hintOpen: !!(tab.vm && tab.vm.hintOpen)
    onHintOpenChanged: hintOpen ? hintPopup.open() : hintPopup.close()
    Component.onCompleted: if (hintOpen) hintPopup.open()

    PanelPopup {
        id: hintPopup
        anchors.centerIn: parent
        width: tab.width
        height: Math.min(implicitHeight, tab.height)
        title: tab.vm ? tab.vm.hintTitle : ""
        onClosed: if (tab.vm) tab.vm.closeHint()

        Text {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "What the check itself requires. Getting to it is not included."
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }

        ListView {
            id: hintList
            Layout.fillWidth: true
            Layout.preferredHeight: Math.min(contentHeight, 440)
            clip: true
            model: tab.vm ? tab.vm.hintLines : []
            ScrollBar.vertical: ScrollBar { }

            delegate: RowLayout {
                id: line
                required property int index
                readonly property var hint: tab.vm.hintLineAt(index)
                width: hintList.width - 12
                spacing: 6

                Item {
                    implicitWidth: line.hint.depth * 14
                }

                Text {
                    visible: line.hint.bullet
                    text: "\u2022"
                    color: theme.faint
                    font.family: theme.font
                    font.pixelSize: 13
                }

                Text {
                    Layout.fillWidth: true
                    wrapMode: Text.WordWrap
                    text: line.hint.heading ? line.hint.text
                          : line.hint.rich(theme.success.toString(), theme.faint.toString(), theme.text.toString())
                    textFormat: line.hint.heading ? Text.PlainText : Text.RichText
                    color: line.hint.heading ? theme.accentBright : theme.text
                    font.family: theme.font
                    font.pixelSize: 13
                    font.weight: line.hint.heading ? Font.DemiBold : Font.Normal
                }
            }
        }
    }
}
