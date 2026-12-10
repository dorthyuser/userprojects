<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:e="urn:example:erp" exclude-result-prefixes="e">
  <xsl:output method="xml" indent="no"/>
  <xsl:template match="/e:CustomerReadResponse">
    <c:CustomerLookupResult xmlns:c="urn:example:sales">
      <c:Name><xsl:value-of select="normalize-space(concat(e:Name1, ' ', e:Name2))"/></c:Name>
      <c:City><xsl:value-of select="e:Address/e:City"/></c:City>
      <c:Blocked>
        <xsl:choose>
          <xsl:when test="e:DeliveryBlock != ''">true</xsl:when>
          <xsl:otherwise>false</xsl:otherwise>
        </xsl:choose>
      </c:Blocked>
    </c:CustomerLookupResult>
  </xsl:template>
</xsl:stylesheet>
