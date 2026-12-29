<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
  <xsl:output method="xml" indent="yes"/>
  
  <xsl:template match="/">
    <MasterData xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <MasterData>
        <!-- Copy all child elements from root into MasterData -->
        <xsl:for-each select="/root/*">
          <xsl:copy>
            <xsl:apply-templates select="."/>
          </xsl:copy>
        </xsl:for-each>
      </MasterData>
    </MasterData>
  </xsl:template>
</xsl:stylesheet>