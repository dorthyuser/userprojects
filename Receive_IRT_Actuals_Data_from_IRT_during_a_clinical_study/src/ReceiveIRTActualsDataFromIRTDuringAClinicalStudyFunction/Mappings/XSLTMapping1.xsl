<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
  <xsl:output method="xml" indent="yes"/>

<xsl:template match="/">
  <IRTActualsInboundData xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
    <IRTActualsInboundData>
      <!-- other copy-ofs -->
      <xsl:copy-of select="/root/IRTIdentifier"/>
      <xsl:copy-of select="/root/protocolID"/>
      <xsl:copy-of select="/root/subjectID"/>
      <xsl:copy-of select="/root/visitNumber"/>
      <xsl:copy-of select="/root/doseLevelID"/>
      <xsl:copy-of select="/root/subjectStatus"/>
      <xsl:copy-of select="/root/countryCode"/>
      <xsl:copy-of select="/root/phaseID"/>
      <xsl:copy-of select="/root/siteID"/>
      
      <!-- Format visitDate to ISO 8601 -->
      <visitDate>
        <xsl:value-of select="/root/visitDate"/>
        <xsl:text>T00:00:00.000Z</xsl:text>
      </visitDate>
      
      <xsl:copy-of select="/root/treatmentArmID"/>
      <xsl:copy-of select="/root/visitType"/>
    </IRTActualsInboundData>
  </IRTActualsInboundData>
</xsl:template>
</xsl:stylesheet>